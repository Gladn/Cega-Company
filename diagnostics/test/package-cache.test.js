import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { mkdtemp, rm } from 'node:fs/promises'
import { createServer } from 'node:http'
import { tmpdir } from 'node:os'
import path from 'node:path'
import test from 'node:test'
import { createPackageCache } from '../src/package-cache.js'

test('package cache separates access and publishes only a completed, verified upload', async (t) => {
  const directory = await mkdtemp(path.join(tmpdir(), 'cega-api-cache-'))
  const readPassword = 'a'.repeat(64)
  const writePassword = 'b'.repeat(64)
  const handle = createPackageCache({ directory, downloadPassword: readPassword, uploadPassword: writePassword })
  const server = createServer((req, res) => handle(req, res, new URL(req.url, 'http://localhost')))
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(async () => {
    await new Promise(resolve => server.close(resolve))
    await rm(directory, { recursive: true, force: true })
  })
  const base = `http://127.0.0.1:${server.address().port}/api/v1/package-cache/${'c'.repeat(64)}`
  const call = (asset, method, token, headers = {}, body) => fetch(`${base}/${asset}`, {
    method, headers: { ...(token ? { authorization: `Bearer ${token}` } : {}), ...headers }, body
  })
  const zip = Buffer.from([80, 75, 3, 4, 17, 18, 19, 20])
  const sha256 = createHash('sha256').update(zip).digest('hex')
  const put = (offset, body, hash = sha256) => call('upload', 'PUT', writePassword, {
    'Upload-Offset': offset, 'Upload-Length': zip.length, 'X-Archive-SHA256': hash
  }, body)

  assert.equal((await call('package-cache.zip', 'HEAD')).status, 401)
  assert.deepEqual(await (await call('status', 'GET')).json(), { available: false })
  assert.equal((await call('package-cache.zip', 'HEAD', writePassword)).status, 401)
  assert.equal((await call('upload', 'HEAD', readPassword)).status, 401)
  assert.equal((await put(0, zip, '0'.repeat(64))).status, 422)
  assert.equal((await call('upload', 'HEAD', writePassword)).headers.get('upload-offset'), '0')
  assert.equal((await put(0, zip.subarray(0, 4))).status, 204)
  assert.deepEqual(await (await call('status', 'GET')).json(), { available: false })
  assert.equal((await call('upload', 'HEAD', writePassword)).headers.get('upload-offset'), '4')
  assert.equal((await call('package-cache.zip', 'HEAD', readPassword)).status, 404)
  assert.equal((await put(0, zip)).status, 409)
  assert.equal((await put(4, zip.subarray(4))).status, 201)
  assert.deepEqual(await (await call('status', 'GET')).json(), { available: true })
  assert.equal((await call('package-cache.zip', 'GET')).status, 401)
  assert.equal((await put(0, zip)).status, 409)
  const ranged = await call('package-cache.zip', 'GET', readPassword, { Range: 'bytes=2-5' })
  assert.equal(ranged.status, 206)
  assert.equal(ranged.headers.get('content-range'), 'bytes 2-5/8')
  assert.deepEqual(Buffer.from(await ranged.arrayBuffer()), zip.subarray(2, 6))
  const checksum = await call('package-cache.zip.sha256', 'GET', readPassword)
  assert.equal(await checksum.text(), `${sha256}  package-cache.zip\n`)
})
