import assert from 'node:assert/strict'
import { mkdtempSync, readdirSync, readFileSync, statSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import test from 'node:test'
import { gzipSync } from 'node:zlib'
import { createServer, formatState } from '../src/server.js'
import { openStore } from '../src/store.js'

const writeToken = 'write-token-0123456789'
const adminToken = 'admin-token-0123456789'
const diagnosticsPassword = 'd'.repeat(64)

async function listen(store, trustForwarded = false, latestVersion = () => '1.35') {
  const server = createServer({ writeToken, adminToken, diagnosticsPassword, store, trustForwarded, latestVersion })
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve))
  const { port } = server.address()
  return { server, base: `http://127.0.0.1:${port}` }
}

async function call(base, method, pathname, token, body, headers = {}) {
  const response = await fetch(base + pathname, {
    method,
    headers: { ...(token ? { authorization: 'Bearer ' + token } : {}), 'content-type': 'application/json', ...headers },
    body: body == null ? undefined : body
  })
  const text = await response.text()
  return { status: response.status, json: text ? JSON.parse(text) : null }
}

async function register(base, id = 'install-000000000001', peerId = 'peer-00001') {
  const created = await call(base, 'POST', '/api/v1/diagnostics/installs', writeToken, JSON.stringify({ installId: id, peerId }))
  assert.equal(created.status, 201)
  assert.match(created.json.uploadToken, /^[0-9a-f]{64}$/)
  return created.json.uploadToken
}

function batch(id = 'batch-0001', peerId = 'peer-00001') {
  return JSON.stringify({
    batchId: id,
    sessionId: 'session-001',
    peerId,
    productVersion: '1.35',
    dropped: 2,
    events: [{ eventId: 'event-0001', sequence: 1, level: 'Error', source: 'Game', message: 'C:\\Users\\Alex\\log failed', utc: '2026-12-14T00:00:00Z' }]
  })
}

test('only the current published build can write sessions, batches or reports', async () => {
  const store = openStore(':memory:')
  let latest = '1.86'
  const { server, base } = await listen(store, false, () => latest)
  try {
    const token = await register(base)
    const session = { sessionId: 'session-latest01', peerId: 'peer-00001' }
    const samples = {
      sessions: session,
      batches: { ...session, batchId: 'batch-latest01', events: [] },
      reports: { ...session, reportId: 'report-latest01', runId: 'run-latest01', dayId: 'day-latest01', report: {} }
    }
    for (const [route, sample] of Object.entries(samples)) {
      const post = productVersion => call(base, 'POST', '/api/v1/diagnostics/' + route, token, JSON.stringify({ ...sample, productVersion }))
      for (const old of ['1.5', '1.50', '1.85', undefined]) {
        assert.deepEqual(await post(old), { status: 426, json: { error: 'update_required', requiredVersion: '1.86' } })
      }
      assert.equal((await post('1.87')).status, 409)
    }
    assert.equal((await call(base, 'GET', '/api/v1/admin/sessions/session-latest01', adminToken)).status, 404)
    for (const [route, sample] of Object.entries(samples)) {
      const result = await call(base, 'POST', '/api/v1/diagnostics/' + route, token, JSON.stringify({ ...sample, productVersion: '1.86' }))
      assert.equal(result.status, route === 'sessions' ? 201 : 200)
    }
    latest = '1.87'
    assert.equal((await call(base, 'GET', '/api/v1/diagnostics/version')).json.requiredVersion, latest)
    const report = JSON.stringify({ ...samples.reports, productVersion: '1.86' })
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/reports', token, report)).status, 426)
    latest = null
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/reports', token, report)).status, 503)
  } finally { server.close(); store.close() }
})

test('installer enrollment uses a separate password and issues a device token', async () => {
  const store = openStore(':memory:')
  const { server, base } = await listen(store)
  try {
    const body = JSON.stringify({ installId: 'install-activation01', peerId: 'peer-00001' })
    const route = '/api/v1/diagnostics/activate'
    assert.equal((await call(base, 'POST', route, null, body)).status, 401)
    assert.equal((await call(base, 'POST', route, writeToken, body)).status, 401)
    const registration = await call(base, 'POST', route, diagnosticsPassword, body)
    assert.equal(registration.status, 201)
    assert.match(registration.json.uploadToken, /^[a-f0-9]{64}$/)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', diagnosticsPassword, batch())).status, 401)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', registration.json.uploadToken, batch())).status, 200)
  } finally { await new Promise(resolve => server.close(resolve)) }
})

test('rejects anonymous writes and duplicate batches', async () => {
  const store = openStore(':memory:')
  const { server, base } = await listen(store)
  try {
    assert.equal((await call(base, 'GET', '/')).json.name, 'CEGA Company API')
    assert.equal((await call(base, 'GET', '/api/v1/health')).status, 200)
    const spec = await call(base, 'GET', '/api/v1/openapi.json')
    assert.equal(spec.status, 200)
    for (const route of ['/', '/api/v1/health', '/api/v1/diagnostics/installs', '/api/v1/diagnostics/sessions', '/api/v1/diagnostics/batches', '/api/v1/diagnostics/reports', '/api/v1/admin/sessions', '/api/v1/admin/sessions/{sessionId}']) {
      assert.ok(spec.json.paths[route], route)
    }
    const docs = await fetch(base + '/api/docs')
    const html = await docs.text()
    assert.equal(docs.status, 200)
    assert.match(html, /swagger-ui/)
    assert.match(html, /\/api\/v1\/openapi\.json/)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', null, batch())).status, 401)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', writeToken, batch())).status, 401)
    const uploadToken = await register(base)
    const first = await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, batch())
    assert.equal(first.status, 200)
    assert.equal(first.json.stored, 1)
    const second = await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, batch())
    assert.equal(second.json.duplicate, true)
    const created = await call(base, 'POST', '/api/v1/diagnostics/sessions', uploadToken, JSON.stringify({
      sessionId: 'session-002', peerId: 'peer-00001', role: 'host', productVersion: '1.35', lockHash: 'abc'
    }))
    assert.equal(created.status, 201)
    const report = await call(base, 'POST', '/api/v1/diagnostics/reports', uploadToken, JSON.stringify({
      reportId: 'report-0001', sessionId: 'session-002', runId: 'run-000001', dayId: 'day-000001', productVersion: '1.35', report: { seed: 7 }
    }))
    assert.equal(report.json.duplicate, false)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/reports', uploadToken, JSON.stringify({
      reportId: 'report-0001', sessionId: 'session-002', runId: 'run-000001', dayId: 'day-000001', productVersion: '1.35', report: { seed: 7 }
    }))).json.duplicate, true)
    assert.equal((await call(base, 'GET', '/api/v1/admin/sessions/session-001', writeToken)).status, 401)
    const view = await call(base, 'GET', '/api/v1/admin/sessions/session-001', adminToken)
    assert.equal(view.status, 200)
    assert.equal(view.json.events[0].message.includes('Alex'), false)
    assert.match(view.json.events[0].message, /player/)
  } finally {
    server.close()
    store.close()
  }
})

test('rejects oversized and invalid payloads and expires old rows', async () => {
  const store = openStore(':memory:')
  const { server, base } = await listen(store)
  try {
    const huge = Buffer.alloc(300000, 1)
    const uploadToken = await register(base)
    const tooBig = await fetch(base + '/api/v1/diagnostics/batches', {
      method: 'POST',
      headers: { authorization: 'Bearer ' + uploadToken, 'content-type': 'application/json' },
      body: huge
    })
    assert.equal(tooBig.status, 413)
    const packed = gzipSync(Buffer.from(batch('batch-0002')))
    const gzipped = await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, packed, { 'content-encoding': 'gzip' })
    assert.equal(gzipped.status, 200)
    store.purgeOlderThan(new Date(Date.now() + 60000).toISOString())
    const gone = await call(base, 'GET', '/api/v1/admin/sessions/session-001', adminToken)
    assert.equal(gone.status, 404)
  } finally {
    server.close()
    store.close()
  }
})

test('stores the sender address and forgets old rounds', async () => {
  const store = openStore(':memory:')
  const { server, base } = await listen(store, true)
  try {
    const uploadToken = await register(base)
    const sent = await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, batch('batch-0099'), { 'cf-connecting-ip': '203.0.113.10' })
    assert.equal(sent.status, 200)
    const mateToken = await register(base, 'install-000000000002', 'peer-00002')
    const mate = JSON.stringify({
      batchId: 'batch-0100', sessionId: 'session-001', peerId: 'peer-00002', role: 'client', productVersion: '1.35', dropped: 0,
      events: [{ eventId: 'event-0002', sequence: 1, level: 'Error', source: 'Game', message: 'C:\\Users\\Alex\\log failed', utc: '2026-12-14T00:00:01Z' }]
    })
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', mateToken, mate)).status, 200)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, mate)).status, 403)
    const view = await call(base, 'GET', '/api/v1/admin/sessions/session-001', adminToken)
    assert.equal(view.json.session.client_ip, null)
    assert.equal(view.json.participants.length, 2)
    assert.equal(view.json.session.product_version, '1.35')
    assert.ok(view.json.groups[0].repeats >= 2)
    for (let i = 0; i < 45; i++) {
      store.saveSession({ sessionId: 'session-old-' + String(i).padStart(2, '0') + 'aaaa', peerId: 'peer-00001', role: 'host', productVersion: '1', lockHash: null, receivedAt: '2000-01-01T00:' + String(i).padStart(2, '0') + ':00.000Z', clientIp: '198.51.100.20' })
    }
    store.purgeOlderThan('1990-01-01T00:00:00.000Z', 40)
    assert.equal((await call(base, 'GET', '/api/v1/admin/sessions/session-old-00aaaa', adminToken)).status, 404)
    assert.equal((await call(base, 'GET', '/api/v1/admin/sessions/session-001', adminToken)).status, 200)
  } finally {
    server.close()
    store.close()
  }
})

test('server state is memory and health, not a player report', () => {
  const store = openStore(':memory:')
  try {
    const line = formatState(store, 'server_state')
    assert.equal(line.service, 'cega-diagnostics')
    assert.equal(line.event, 'server_state')
    assert.equal(line.ok, true)
    assert.equal(line.level, 'info')
    assert.equal(line.sessions, 0)
    assert.equal(typeof line.rss, 'number')
    assert.equal(line.dbBytes, 0)
    assert.equal(JSON.stringify(line).includes('message'), false)
    const failed = formatState(store, 'process_error', { failed: true, code: 'retention_failed' })
    assert.equal(failed.ok, false)
    assert.equal(failed.level, 'error')
    assert.equal(failed.code, 'retention_failed')
  } finally {
    store.close()
  }
})

test('repeat deliveries add up and a replay does not double count', async () => {
  const store = openStore(':memory:')
  const { server, base } = await listen(store)
  try {
    const uploadToken = await register(base)
    const packet = (batchId, eventId, repeats) => JSON.stringify({
      batchId, sessionId: 'session-001', peerId: 'peer-00001', role: 'host', productVersion: '1.35', dropped: 0,
      events: [{ eventId, sequence: 1, repeats, level: 'Error', source: 'Game', message: 'boom', utc: '2026-12-14T00:00:00Z' }]
    })
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, packet('batch-r1', 'event-r1', 100))).status, 200)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, packet('batch-r2', 'event-r2', 25))).status, 200)
    assert.equal((await call(base, 'POST', '/api/v1/diagnostics/batches', uploadToken, packet('batch-r1', 'event-r1', 100))).status, 200)
    const view = await call(base, 'GET', '/api/v1/admin/sessions/session-001', adminToken)
    assert.equal(view.json.groups[0].repeats, 125)
  } finally {
    server.close()
    store.close()
  }
})

test('repository files do not carry a private key', () => {
  const root = path.resolve(import.meta.dirname, '..')
  const files = walk(root)
  for (const file of files) {
    const text = readFileSync(file, 'utf8')
    const marker = '-----BEGIN ' + 'OPENSSH PRIVATE KEY-----'
    assert.equal(text.includes(marker), false, file)
  }
})

function walk(directory) {
  const found = []
  for (const name of readdirSync(directory)) {
    if (name === 'private' || name === 'node_modules') continue
    const full = path.join(directory, name)
    if (statSync(full).isDirectory()) found.push(...walk(full))
    else found.push(full)
  }
  return found
}
