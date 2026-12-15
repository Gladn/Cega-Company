import { createHash, timingSafeEqual } from 'node:crypto'
import { createReadStream, createWriteStream } from 'node:fs'
import { mkdir, readFile, rename, rm, stat, truncate, writeFile } from 'node:fs/promises'
import { pipeline } from 'node:stream/promises'
import path from 'node:path'
import { inspectPackageArchive } from './package-inventory.js'

const hex = /^[a-f0-9]{64}$/
const chunkLimit = 16 * 1024 ** 2
const archiveLimit = 4 * 1024 ** 3
const prefix = '/api/v1/package-cache/'
const latestStatus = prefix + 'latest/status'
const route = /^\/api\/v1\/package-cache\/([a-f0-9]{64})\/(package-cache\.zip(?:\.sha256)?|upload|status)$/

function reply(res, status, body, headers = {}) {
  res.writeHead(status, { 'Cache-Control': 'no-store, no-transform', 'Content-Type': 'application/json', ...headers })
  res.end(body ? JSON.stringify(body) : undefined)
}

function authorized(req, secret) {
  const raw = req.headers.authorization ?? ''
  if (!hex.test(secret ?? '') || !/^Bearer [a-f0-9]{64}$/.test(raw)) return false
  return timingSafeEqual(Buffer.from(raw.slice(7)), Buffer.from(secret))
}

function integer(value) {
  return /^\d{1,12}$/.test(value ?? '') ? Number(value) : -1
}

async function sizeOf(file) {
  try { return (await stat(file)).size }
  catch (error) { if (error.code === 'ENOENT') return 0; throw error }
}

async function cacheStatus(directory, key) {
  const folder = path.join(directory, key)
  const file = path.join(folder, 'package-cache.zip')
  const [zipSize, hashSize] = await Promise.all([sizeOf(file), sizeOf(file + '.sha256')])
  if (!zipSize) return 'missing'
  if (!hashSize) return 'mismatch'
  try { return (await inspectPackageArchive(file)).lockHash === key ? 'current' : 'mismatch' }
  catch { return 'mismatch' }
}

async function uploadState(file) {
  try { return JSON.parse(await readFile(file, 'utf8')) }
  catch (error) { if (error.code === 'ENOENT') return null; throw error }
}

async function download(req, res, file, asset) {
  const size = await sizeOf(file)
  if (!size) return reply(res, 404, { error: 'not_found' })
  let start = 0, end = size - 1
  const range = req.headers.range
  if (range) {
    const match = /^bytes=(\d{1,12})-(\d{0,12})$/.exec(range)
    if (match) {
      start = Number(match[1])
      if (match[2]) end = Math.min(end, Number(match[2]))
    }
    if (!match || start >= size || start > end)
      return reply(res, 416, null, { 'Content-Range': `bytes */${size}` })
  }
  const headers = {
    'Content-Type': asset.endsWith('.sha256') ? 'text/plain; charset=us-ascii' : 'application/zip',
    'Content-Length': end - start + 1,
    'Accept-Ranges': 'bytes',
    'Cache-Control': 'no-store, no-transform'
  }
  if (range) headers['Content-Range'] = `bytes ${start}-${end}/${size}`
  res.writeHead(range ? 206 : 200, headers)
  if (req.method === 'HEAD') return res.end()
  await pipeline(createReadStream(file, { start, end }), res)
}

export function createPackageCache({ directory, downloadPassword, uploadPassword, latestPackages, allowStatus = () => true } = {}) {
  const busy = new Set()
  return async (req, res, url) => {
    if (!url.pathname.startsWith(prefix)) return false
    try {
      const match = route.exec(url.pathname)
      const latest = url.pathname === latestStatus
      if (!match && !latest) { reply(res, 404, { error: 'not_found' }); return true }
      if (latest || match[2] === 'status') {
        if (req.method !== 'GET') { reply(res, 405, { error: 'method_not_allowed' }, { Allow: 'GET' }); return true }
        if (!allowStatus(req)) { reply(res, 429, { error: 'rate_limited' }); return true }
        if (!directory || !hex.test(downloadPassword ?? '')) { reply(res, 503, { error: 'cache_unavailable' }); return true }
        const expected = latest ? await latestPackages?.() : { lockHash: match[1] }
        if (!expected) { reply(res, 503, { error: 'release_inventory_unavailable' }); return true }
        const state = await cacheStatus(directory, expected.lockHash)
        const info = latest ? { version: expected.version, packageCount: expected.packageCount } : {}
        reply(res, 200, { ...info, state, available: state === 'current' })
        return true
      }
      const [, key, asset] = match
      const upload = asset === 'upload'
      if (!authorized(req, upload ? uploadPassword : downloadPassword)) {
        reply(res, 401, { error: 'unauthorized' }, { 'WWW-Authenticate': 'Bearer' })
        return true
      }
      const destination = path.join(directory, key)
      if (!upload) {
        if (req.method === 'GET' || req.method === 'HEAD') await download(req, res, path.join(destination, asset), asset)
        else reply(res, 405, { error: 'method_not_allowed' }, { Allow: 'GET, HEAD' })
        return true
      }
      if (req.method !== 'HEAD' && req.method !== 'PUT') {
        reply(res, 405, { error: 'method_not_allowed' }, { Allow: 'HEAD, PUT' })
        return true
      }
      const stage = path.join(directory, `.${key}.upload`)
      const zip = path.join(stage, 'package-cache.zip')
      const metadata = path.join(stage, 'upload.json')
      if (await sizeOf(path.join(destination, 'package-cache.zip'))) {
        reply(res, 409, { error: 'already_published' })
        return true
      }
      if (req.method === 'HEAD') {
        reply(res, 200, null, { 'Upload-Offset': (await uploadState(metadata))?.offset ?? 0 })
        return true
      }
      const offset = integer(req.headers['upload-offset'])
      const total = integer(req.headers['upload-length'])
      const length = integer(req.headers['content-length'])
      const sha256 = req.headers['x-archive-sha256']
      if (length > chunkLimit || total > archiveLimit) { reply(res, 413, { error: 'size_limit' }); return true }
      if (offset < 0 || length < 1 || offset + length > total || !hex.test(sha256 ?? '')) {
        reply(res, 400, { error: 'invalid_upload_headers' }); return true
      }
      if (busy.has(key)) { reply(res, 409, { error: 'upload_in_progress' }); return true }
      busy.add(key)
      try {
        if (await sizeOf(path.join(destination, 'package-cache.zip'))) {
          reply(res, 409, { error: 'already_published' }); return true
        }
        const state = await uploadState(metadata)
        const current = state?.offset ?? 0
        if (current !== offset) {
          reply(res, 409, { error: 'wrong_offset' }, { 'Upload-Offset': current }); return true
        }
        if (offset && (state.total !== total || state.sha256 !== sha256)) {
          reply(res, 409, { error: 'different_archive' }); return true
        }
        await mkdir(stage, { recursive: true, mode: 0o700 })
        const stagedSize = await sizeOf(zip)
        if (stagedSize < current) throw new Error('incomplete_stage')
        if (stagedSize > current) await truncate(zip, current)
        try {
          await pipeline(req, createWriteStream(zip, { flags: 'a', mode: 0o600 }))
          if (await sizeOf(zip) !== offset + length) throw new Error('incomplete_chunk')
        } catch (error) {
          if (await sizeOf(zip)) await truncate(zip, offset)
          throw error
        }
        const next = offset + length
        if (next !== total) {
          const transaction = metadata + '.tmp'
          await writeFile(transaction, JSON.stringify({ total, sha256, offset: next }), { mode: 0o600 })
          await rename(transaction, metadata)
          reply(res, 204, null, { 'Upload-Offset': next })
          return true
        }
        const archive = await inspectPackageArchive(zip).catch(() => null)
        const hash = createHash('sha256')
        if (archive?.lockHash === key) {
          for await (const chunk of createReadStream(zip)) hash.update(chunk)
        }
        if (archive?.lockHash !== key || hash.digest('hex') !== sha256) {
          await rm(stage, { recursive: true, force: true })
          reply(res, 422, { error: 'invalid_archive_or_checksum' }); return true
        }
        await writeFile(path.join(stage, 'package-cache.zip.sha256'), `${sha256}  package-cache.zip\n`, { mode: 0o600 })
        await rename(stage, destination)
        reply(res, 201, { bytes: next, sha256 }, { 'Upload-Offset': next })
      } finally { busy.delete(key) }
    } catch (error) {
      if (!res.headersSent && !res.destroyed) reply(res, 500, { error: 'package_cache_failed' })
      else if (!res.writableEnded) res.destroy()
    }
    return true
  }
}
