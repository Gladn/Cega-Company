import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises'
import { createServer } from 'node:http'
import { tmpdir } from 'node:os'
import path from 'node:path'
import test from 'node:test'
import { buffer } from 'node:stream/consumers'
import yazl from 'yazl'
import { createPackageCache } from '../src/package-cache.js'
import { createLatestPackageLookup } from '../src/package-inventory.js'

test('latest package status uses the published release lock and skips bundled content', async () => {
  let version = '1.98'
  const fetched = []
  const latest = createLatestPackageLookup(() => version, async url => {
    fetched.push(url)
    if (url.includes('/v1.98/')) return new Response(' Example-Extra-1.0.0 \r\nY4NGZ313-Y4NGZContent-1.1.1\r\n')
    return new Response('Example-Extra-2.0.0\n')
  })
  const initial = await latest()
  assert.equal(initial.version, '1.98')
  assert.equal(initial.packageCount, 1)
  assert.equal(initial.lockHash, createHash('sha256').update('Example-Extra-1.0.0').digest('hex'))
  await latest()
  assert.equal(fetched.length, 1)
  version = '1.99'
  const updated = await latest()
  assert.notEqual(updated.lockHash, initial.lockHash)
  assert.match(fetched.at(-1), /\/v1\.99\/app\/MODS-LOCK\.txt$/)
})

test('package cache separates access and publishes only a completed, verified upload', async (t) => {
  const directory = await mkdtemp(path.join(tmpdir(), 'cega-api-cache-'))
  const readPassword = 'a'.repeat(64)
  const writePassword = 'b'.repeat(64)
  const packageId = 'Example-Extra-1.0.0'
  const lockHash = createHash('sha256').update(packageId).digest('hex')
  const expected = { version: '1.99', lockHash, packageCount: 1 }
  const publicInfo = { version: expected.version, packageCount: expected.packageCount }
  const handle = createPackageCache({ directory, downloadPassword: readPassword, uploadPassword: writePassword,
    latestPackages: () => expected })
  const server = createServer((req, res) => handle(req, res, new URL(req.url, 'http://localhost')))
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(async () => {
    await new Promise(resolve => server.close(resolve))
    await rm(directory, { recursive: true, force: true })
  })
  const origin = `http://127.0.0.1:${server.address().port}/api/v1/package-cache`
  const base = `${origin}/${lockHash}`
  const call = (asset, method, token, headers = {}, body) => fetch(`${base}/${asset}`, {
    method, headers: { ...(token ? { authorization: `Bearer ${token}` } : {}), ...headers }, body
  })
  const archive = new yazl.ZipFile()
  archive.addBuffer(Buffer.from('fixture'), `package-cache/${packageId}.zip`)
  archive.end()
  const zip = await buffer(archive.outputStream)
  const sha256 = createHash('sha256').update(zip).digest('hex')
  const put = (offset, body, hash = sha256) => call('upload', 'PUT', writePassword, {
    'Upload-Offset': offset, 'Upload-Length': zip.length, 'X-Archive-SHA256': hash
  }, body)

  assert.equal((await call('package-cache.zip', 'HEAD')).status, 401)
  const latest = async () => (await fetch(origin + '/latest/status')).json()
  assert.deepEqual(await latest(), { ...publicInfo, state: 'missing', available: false })
  assert.equal((await call('package-cache.zip', 'HEAD', writePassword)).status, 401)
  assert.equal((await call('upload', 'HEAD', readPassword)).status, 401)
  assert.equal((await put(0, zip, '0'.repeat(64))).status, 422)
  assert.equal((await call('upload', 'HEAD', writePassword)).headers.get('upload-offset'), '0')
  assert.equal((await put(0, zip.subarray(0, 4))).status, 204)
  assert.deepEqual(await (await call('status', 'GET')).json(), { state: 'missing', available: false })
  assert.equal((await call('upload', 'HEAD', writePassword)).headers.get('upload-offset'), '4')
  assert.equal((await call('package-cache.zip', 'HEAD', readPassword)).status, 404)
  assert.equal((await put(0, zip)).status, 409)
  assert.equal((await put(4, zip.subarray(4))).status, 201)
  assert.deepEqual(await latest(), { ...publicInfo, state: 'current', available: true })
  assert.equal((await call('package-cache.zip', 'GET')).status, 401)
  assert.equal((await put(0, zip)).status, 409)
  const ranged = await call('package-cache.zip', 'GET', readPassword, { Range: 'bytes=2-5' })
  assert.equal(ranged.status, 206)
  assert.equal(ranged.headers.get('content-range'), `bytes 2-5/${zip.length}`)
  assert.deepEqual(Buffer.from(await ranged.arrayBuffer()), zip.subarray(2, 6))
  const checksum = await call('package-cache.zip.sha256', 'GET', readPassword)
  assert.equal(await checksum.text(), `${sha256}  package-cache.zip\n`)

  const wrongHash = 'c'.repeat(64)
  const rejected = await fetch(`${origin}/${wrongHash}/upload`, { method: 'PUT', body: zip, headers: {
    authorization: `Bearer ${writePassword}`, 'Upload-Offset': 0, 'Upload-Length': zip.length, 'X-Archive-SHA256': sha256
  } })
  assert.equal(rejected.status, 422)
  const wrongFolder = path.join(directory, wrongHash)
  await mkdir(wrongFolder)
  await writeFile(path.join(wrongFolder, 'package-cache.zip'), zip)
  await writeFile(path.join(wrongFolder, 'package-cache.zip.sha256'), sha256)
  assert.equal((await (await fetch(`${origin}/${wrongHash}/status`)).json()).state, 'mismatch')
})
