import { projectSessionReport } from './report-projection.js'
import http from 'node:http'
import { createHash, timingSafeEqual, randomBytes } from 'node:crypto'
import { gunzipSync } from 'node:zlib'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { openStore } from './store.js'
import { docsPage, openApi } from './openapi.js'
import { parseEnv } from 'node:util'
import { createPackageCache } from './package-cache.js'
import { compareVersions, createLatestVersionLookup, versionPattern } from './release-version.js'
import { sendSessionArchive } from './session-archive.js'
import { fingerprintV2, readExtra } from './event-fields.js'
import { createLatestPackageLookup } from './package-inventory.js'

const MAX_BODY = 262144
const MAX_INFLATED = 1048576
const MAX_EVENTS = 200
const MAX_MESSAGE = 2000
const ID = /^[A-Za-z0-9-]{8,80}$/
const versionedWrites = new Set(['/api/v1/diagnostics/sessions', '/api/v1/diagnostics/batches', '/api/v1/diagnostics/reports'])

export function createServer(options) {
  const writeToken = requiredSecret(options.writeToken, 'write')
  const adminToken = requiredSecret(options.adminToken, 'admin')
  const store = options.store
  const hits = new Map()
  const latestVersion = options.latestVersion ?? createLatestVersionLookup()
  const packageCache = createPackageCache({
    ...options.packageCache,
    latestPackages: createLatestPackageLookup(latestVersion),
    allowStatus: req => allow(hits, 'cache-status:' + clientAddress(req, options.trustForwarded === true))
  })
  let archiveActive = false
  return http.createServer(async (req, res) => {
    try {
      const url = new URL(req.url, 'http://diagnostics.local')
      if (await packageCache(req, res, url)) return
      if (req.method === 'GET' && (url.pathname === '/' || url.pathname === '')) {
        return send(res, 200, { name: 'CEGA Company API', health: '/api/v1/health', docs: '/api/docs' })
      }
      if (req.method === 'GET' && (url.pathname === '/api/v1/health' || url.pathname === '/health/live')) return send(res, 200, { ok: true })
      if (req.method === 'GET' && (url.pathname === '/api/v1/health/ready' || url.pathname === '/health/ready')) {
        try { store.status(); return send(res, 200, { ok: true, db: true }) }
        catch { return send(res, 503, { ok: false, db: false }) }
      }
      if (req.method === 'GET' && url.pathname === '/api/v1/openapi.json') return send(res, 200, openApi)
      if (req.method === 'GET' && (url.pathname === '/api/docs' || url.pathname === '/api/docs/')) return sendText(res, 200, docsPage, 'text/html; charset=utf-8')
      const address = clientAddress(req, options.trustForwarded === true)
      if (!allow(hits, address)) return send(res, 429, { error: 'rate_limited' })
      if (req.method === 'GET' && url.pathname === '/api/v1/diagnostics/version') {
        res.setHeader('Cache-Control', 'no-store')
        const requiredVersion = await latestVersion()
        if (!requiredVersion) return send(res, 503, { error: 'release_version_unavailable' })
        return send(res, 200, { requiredVersion })
      }
      const activation = url.pathname === '/api/v1/diagnostics/activate'
      if (req.method === 'POST' && (activation || url.pathname === '/api/v1/diagnostics/installs')) {
        if (!allow(hits, 'reg:' + address, 10)) return send(res, 429, { error: 'rate_limited' })
        const password = activation ? options.diagnosticsPassword : writeToken
        if (!password || !authorized(req, password)) return send(res, 401, { error: 'unauthorized' })
        const registered = await readJson(req)
        const installId = id(registered.installId, 'installId')
        const peerId = id(registered.peerId, 'peerId')
        const uploadToken = randomBytes(32).toString('hex')
        const saved = store.saveInstall(installId, tokenHash(uploadToken), peerId, new Date().toISOString())
        if (saved === 'exists') return send(res, 409, { error: 'install_exists' })
        if (saved === 'revoked') return send(res, 403, { error: 'revoked' })
        return send(res, 201, { uploadToken })
      }
      if (req.method === 'GET' && url.pathname === '/api/v1/admin/sessions/archive.zip') {
        res.setHeader('Cache-Control', 'private, no-store')
        if (!authorized(req, adminToken)) return send(res, 401, { error: 'unauthorized' })
        const values = url.searchParams.getAll('count')
        const count = values.length ? Number(values[0]) : 5
        if (values.length > 1 || (values.length && !/^[1-9]\d?$/.test(values[0])) || count > 40) {
          return send(res, 400, { error: 'invalid_count', min: 1, max: 40 })
        }
        if (archiveActive) return send(res, 409, { error: 'export_in_progress' })
        archiveActive = true
        try { await sendSessionArchive(res, store, count) }
        catch (error) { if (error.code !== 'ERR_STREAM_PREMATURE_CLOSE') throw error }
        finally { archiveActive = false }
        return
      }
      if (req.method === 'GET' && url.pathname === '/api/v1/admin/sessions') {
        if (!authorized(req, adminToken)) return send(res, 401, { error: 'unauthorized' })
        return send(res, 200, { sessions: store.listSessions(50) })
      }
      const eventsMatch = /^\/api\/v1\/admin\/sessions\/([A-Za-z0-9-]{8,80})\/events$/.exec(url.pathname)
      if (req.method === 'GET' && eventsMatch) {
        if (!authorized(req, adminToken)) return send(res, 401, { error: 'unauthorized' })
        const limit = Math.max(1, Math.min(200, Number(url.searchParams.get('limit')) || 50))
        const offset = Math.max(0, Number(url.searchParams.get('offset')) || 0)
        return send(res, 200, { events: store.listEvents(eventsMatch[1], limit, offset) })
      }
      const sessionMatch = /^\/api\/v1\/admin\/sessions\/([A-Za-z0-9-]{8,80})$/.exec(url.pathname)
      if (req.method === 'GET' && sessionMatch) {
        if (!authorized(req, adminToken)) return send(res, 401, { error: 'unauthorized' })
        const found = store.getSession(sessionMatch[1])
        if (!found) return send(res, 404, { error: 'not_found' })
        return send(res, 200, found)
      }
      if (!canWrite(req, store, writeToken)) return send(res, 401, { error: 'unauthorized' })
      if (req.method !== 'POST' || !versionedWrites.has(url.pathname)) return send(res, 404, { error: 'not_found' })
      const body = await readJson(req)
      const requiredVersion = await latestVersion()
      if (!requiredVersion) return send(res, 503, { error: 'release_version_unavailable' })
      const submittedVersion = body?.productVersion
      if (submittedVersion !== requiredVersion) {
        const ahead = typeof submittedVersion === 'string' && versionPattern.test(submittedVersion)
          && compareVersions(submittedVersion, requiredVersion) > 0
        return send(res, ahead ? 409 : 426, { error: ahead ? 'release_not_current' : 'update_required', requiredVersion })
      }
      const receivedAt = new Date().toISOString()
      const install = store.findInstall(tokenHash(presentedToken(req)))
      if (req.method === 'POST' && url.pathname === '/api/v1/diagnostics/sessions') {
        const row = readSession(body, receivedAt)
        if (row.peerId && install && install.peer_id && row.peerId !== install.peer_id) return send(res, 403, { error: 'peer_mismatch' })
        store.saveSession(row)
        store.touchInstall(install.install_id, receivedAt)
        return send(res, 201, { sessionId: row.sessionId })
      }
      if (req.method === 'POST' && url.pathname === '/api/v1/diagnostics/batches') {
        const row = readBatch(body, receivedAt)
        if (install && install.peer_id && row.peerId !== install.peer_id) return send(res, 403, { error: 'peer_mismatch' })
        const saved = store.saveBatch(row, readEvents(body))
        store.touchInstall(install.install_id, receivedAt)
        return send(res, 200, saved)
      }
      if (req.method === 'POST' && url.pathname === '/api/v1/diagnostics/reports') {
        const row = readReport(body, receivedAt)
        if (!row.sessionId) return send(res, 400, { error: 'session_required' })
        if (!install || !store.reportWriteAllowed(row.sessionId, install.peer_id)) return send(res, 403, { error: 'session_forbidden' })
        const saved = store.saveReport(row)
        if (saved.conflict) return send(res, 409, { error: 'revision_conflict' })
        store.touchInstall(install.install_id, receivedAt)
        return send(res, 200, saved)
      }
      send(res, 404, { error: 'not_found' })
    } catch (error) {
      const status = error.status || 500
      if (!error.status || status >= 500) writeState(store, 'process_error', { failed: true, code: error.code || error.name || 'unhandled' })
      if (!res.headersSent) send(res, status, { error: error.code || 'internal' })
    }
  })
}

function readSession(body, receivedAt) {
  return {
    sessionId: id(body.sessionId, 'sessionId'),
    peerId: optionalId(body.peerId),
    role: optionalText(body.role, 16),
    productVersion: optionalText(body.productVersion, 32),
    lockHash: optionalText(body.lockHash, 64),
    receivedAt
  }
}

function readBatch(body, receivedAt) {
  return {
    batchId: id(body.batchId, 'batchId'),
    sessionId: id(body.sessionId, 'sessionId'),
    peerId: id(body.peerId, 'peerId'),
    role: optionalText(body.role, 16),
    productVersion: optionalText(body.productVersion, 32),
    dropped: Math.max(0, Math.min(1000000, Number(body.dropped) || 0)),
    receivedAt
  }
}

function readEvents(body) {
  if (!Array.isArray(body.events) || body.events.length > MAX_EVENTS) fail(400, 'invalid_events')
  return body.events.map((event) => {
    const extra = readExtra(event, fail)
    return {
      eventId: id(event.eventId, 'eventId'),
      sequence: Number.isInteger(event.sequence) ? event.sequence : null,
      level: optionalText(event.level, 16),
      source: optionalText(clean(event.source), 80),
      message: optionalText(clean(event.message), MAX_MESSAGE),
      utc: optionalText(event.utc, 40),
      role: optionalText(event.role, 16),
      phase: optionalText(event.phase, 32),
      moon: optionalText(event.moon, 64),
      seed: Number.isInteger(event.seed) ? event.seed : null,
      repeats: Math.max(1, Math.min(1000000, Number(event.repeats) || 1)),
      fingerprint: extra.eventType ? createHash('sha256').update(fingerprintV2(event)).digest('hex').slice(0, 16) : fingerprintOf(event),
      schemaVersion: extra.schemaVersion,
      eventType: extra.eventType,
      stack: extra.stack == null ? null : clean(extra.stack).slice(0, 12288),
      detail: extra.detail,
      objectKey: optionalText(event.objectKey, 160),
      scene: optionalText(event.scene, 80),
      frame: Number.isInteger(event.frame) ? event.frame : null,
      contextStatus: optionalText(event.contextStatus, 32)
    }
  })
}

function readReport(body, receivedAt) {
  const encoded = JSON.stringify(projectSessionReport(body.report))
  if (encoded.length > 200000) fail(413, 'report_too_large')
  return {
    reportId: id(body.reportId, 'reportId'),
    sessionId: optionalId(body.sessionId),
    runId: id(body.runId, 'runId'),
    dayId: id(body.dayId, 'dayId'),
    receivedAt,
    body: encoded,
    revision: Math.max(1, Math.min(1000000, Number(body.revision) || 1)),
    contentHash: optionalText(body.contentHash, 64)
  }
}

export function clean(value) {
  return String(value ?? '')
    .replace(/[A-Za-z]:\\Users\\[^\\]+/gi, 'C:\\Users\\player')
    .replace(/\/home\/[^/\s]+/g, '/home/player')
    .replace(/Bearer\s+[A-Za-z0-9._~+/-]+/gi, 'Bearer [redacted]')
    .replace(/BEGIN [A-Z ]*PRIVATE KEY/g, '[redacted key]')
}

function id(value, name) {
  if (typeof value !== 'string' || !ID.test(value)) fail(400, 'invalid_' + name)
  return value
}

function optionalId(value) {
  if (value == null || value === '') return null
  return id(value, 'id')
}

function optionalText(value, max) {
  if (value == null) return null
  return String(value).slice(0, max)
}

function authorized(req, expected) {
  const header = req.headers.authorization || ''
  const match = /^Bearer\s+([A-Za-z0-9._~+/-]{16,200})$/.exec(header)
  if (!match) return false
  const given = Buffer.from(match[1])
  const want = Buffer.from(expected)
  return given.length === want.length && timingSafeEqual(given, want)
}

function clientAddress(req, trustForwarded) {
  const peer = req.socket.remoteAddress || 'unknown'
  if (!trustForwarded) return peer
  const local = peer === '127.0.0.1' || peer === '::1' || peer === '::ffff:127.0.0.1'
  const forwarded = String(req.headers['cf-connecting-ip'] || '').trim()
  if (local && /^[0-9a-fA-F:.]+$/.test(forwarded) && forwarded.length <= 64) return forwarded
  return peer
}

function allow(hits, ip, limit = 60) {
  const now = Date.now()
  if (hits.size > 2000) {
    for (const [key, row] of hits) {
      if (now - row.start > 60000) hits.delete(key)
    }
    if (hits.size > 2000) {
      const oldest = hits.keys().next().value
      if (oldest) hits.delete(oldest)
    }
  }
  const row = hits.get(ip)
  if (!row || now - row.start > 60000) {
    hits.set(ip, { start: now, count: 1 })
    return true
  }
  row.count += 1
  return row.count <= limit
}

function tokenHash(token) {
  return createHash('sha256').update(token).digest('hex')
}

function presentedToken(req) {
  const match = /^Bearer\s+([A-Za-z0-9._~+/-]{16,200})$/.exec(req.headers.authorization || '')
  return match ? match[1] : ''
}

function canWrite(req, store, bootstrap) {
  const token = presentedToken(req)
  if (!token || token === bootstrap) return false
  const row = store.findInstall(tokenHash(token))
  if (!row) return false
  if (row.revoked === 1) {
    const error = new Error('revoked')
    error.status = 403
    error.code = 'revoked'
    throw error
  }
  return true
}

function fingerprintOf(event) {
  const message = String(event.message || '')
  const type = (message.split('\n')[0] || '').replace(/\d+/g, '#').slice(0, 120)
  const stack = message.split('\n').filter((line) => line.trim().startsWith('at ') || line.includes('wrapper dynamic-method')).slice(0, 4).join('\n').replace(/\d+/g, '#')
  return createHash('sha256').update([event.level || '', event.source || '', type, stack].join('\n')).digest('hex').slice(0, 16)
}

function requiredSecret(value, name) {
  if (typeof value !== 'string' || value.length < 16) fail(500, 'missing_' + name + '_token')
  return value
}

async function readJson(req) {
  const chunks = []
  let size = 0
  for await (const chunk of req) {
    size += chunk.length
    if (size > MAX_BODY) fail(413, 'body_too_large')
    chunks.push(chunk)
  }
  let raw = Buffer.concat(chunks)
  if (String(req.headers['content-encoding'] || '') === 'gzip') {
    try { raw = gunzipSync(raw, { maxOutputLength: MAX_INFLATED }) }
    catch { fail(413, 'invalid_gzip') }
  }
  if (raw.length > MAX_INFLATED) fail(413, 'body_too_large')
  try { return JSON.parse(raw.toString('utf8')) }
  catch { fail(400, 'invalid_json') }
}

function send(res, status, body) {
  sendText(res, status, JSON.stringify(body), 'application/json; charset=utf-8')
}

function sendText(res, status, payload, type) {
  res.writeHead(status, { 'content-type': type, 'content-length': Buffer.byteLength(payload) })
  res.end(payload)
}

function fail(status, code) {
  const error = new Error(code)
  error.status = status
  error.code = code
  throw error
}

function readSecretFile(path) {
  return readFileSync(path, 'utf8').trim()
}

const invoked = process.argv[1] ? pathToFileURL(path.resolve(process.argv[1])).href : ''
if (invoked === import.meta.url) {
  const writeToken = process.env.DIAGNOSTICS_WRITE_TOKEN || readSecretFile(process.env.DIAGNOSTICS_WRITE_TOKEN_FILE)
  const adminToken = process.env.DIAGNOSTICS_ADMIN_TOKEN || readSecretFile(process.env.DIAGNOSTICS_ADMIN_TOKEN_FILE)
  const store = openStore(process.env.DIAGNOSTICS_DB || '/data/diagnostics.sqlite')
  const days = Number(process.env.DIAGNOSTICS_RETENTION_DAYS || 3)
  const purge = () => {
    const cutoff = new Date(Date.now() - days * 86400000).toISOString()
    store.purgeOlderThan(cutoff)
  }
  const purgeSafely = () => {
    try { purge() }
    catch { writeState(store, 'process_error', { failed: true, code: 'retention_failed' }) }
  }
  purgeSafely()
  const timer = setInterval(purgeSafely, 60 * 60 * 1000)
  timer.unref()
  const stateTimer = setInterval(() => writeState(store, 'server_state'), 60 * 1000)
  stateTimer.unref()
  process.on('uncaughtException', (error) => {
    writeState(store, 'process_error', { failed: true, code: (error && error.code) || 'uncaught' })
    process.exit(1)
  })
  process.on('unhandledRejection', (error) => {
    writeState(store, 'process_error', { failed: true, code: (error && error.code) || 'unhandled_rejection' })
    process.exit(1)
  })
  let cacheSecrets = {}
  try { cacheSecrets = parseEnv(readFileSync('/run/secrets/package-cache.env', 'utf8')) }
  catch (error) { if (error.code !== 'ENOENT') throw error }
  const packageCache = {
    directory: '/srv/cega-package-cache',
    downloadPassword: cacheSecrets.CEGA_CACHE_DOWNLOAD_PASSWORD,
    uploadPassword: cacheSecrets.CEGA_CACHE_UPLOAD_PASSWORD
  }
  let diagnosticsPassword
  try { diagnosticsPassword = readFileSync('/run/secrets/diagnostics-enrollment-password', 'utf8').trim() }
  catch (error) { if (error.code !== 'ENOENT') throw error }
  if (!/^[a-f0-9]{64}$/.test(diagnosticsPassword ?? '')) diagnosticsPassword = undefined
  const server = createServer({ writeToken, adminToken, diagnosticsPassword, store, trustForwarded: true, packageCache })
  server.listen(Number(process.env.PORT || 8787), '0.0.0.0', () => writeState(store, 'server_state'))
}

export function formatState(store, event, extra = {}) {
  let counts = { sessions: null, events: null, batches: null, dbBytes: null }
  let ok = true
  try { counts = store.status() }
  catch { ok = false }
  if (extra.failed) ok = false
  const memory = process.memoryUsage()
  const line = {
    level: ok ? 'info' : 'error',
    event,
    service: 'cega-diagnostics',
    ok,
    rss: memory.rss,
    heapUsed: memory.heapUsed,
    heapTotal: memory.heapTotal,
    uptimeSec: Math.round(process.uptime()),
    sessions: counts.sessions,
    events: counts.events,
    batches: counts.batches,
    dbBytes: counts.dbBytes
  }
  if (extra.code) line.code = String(extra.code).slice(0, 80)
  return line
}

export function writeState(store, event, extra) {
  const line = formatState(store, event, extra)
  const text = JSON.stringify(line)
  if (line.level === 'error') console.error(text)
  else console.log(text)
  return line
}

export function newToken() {
  return randomBytes(32).toString('hex')
}
