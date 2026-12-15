import assert from 'node:assert/strict'
import test from 'node:test'
import { buffer } from 'node:stream/consumers'
import yauzl from 'yauzl'
import { createServer } from '../src/server.js'
import { openStore } from '../src/store.js'

async function extract(zip) {
  const archive = await new Promise((resolve, reject) => {
    yauzl.fromBuffer(zip, { lazyEntries: true }, (error, file) => error ? reject(error) : resolve(file))
  })
  return new Promise((resolve, reject) => {
    const files = new Map()
    archive.on('error', reject)
    archive.on('end', () => resolve(files))
    archive.on('entry', entry => {
      archive.openReadStream(entry, async (error, stream) => {
        if (error) return reject(error)
        try {
          files.set(entry.fileName, (await buffer(stream)).toString('utf8'))
          archive.readEntry()
        } catch (error) { reject(error) }
      })
    })
    archive.readEntry()
  })
}

test('exports a configurable number of newest game sessions with full diagnostic rows', async t => {
  const adminToken = 'test-admin-token-012345'
  const writeToken = 'test-write-token-012345'
  const store = openStore(':memory:')
  const server = createServer({ store, adminToken, writeToken })
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(async () => {
    await new Promise(resolve => server.close(resolve))
    store.close()
  })
  const base = `http://127.0.0.1:${server.address().port}/api/v1/admin/sessions/archive.zip`
  const auth = { headers: { authorization: `Bearer ${adminToken}` } }
  const row = { peerId: 'peer-test01', role: 'host', productVersion: '1.88', lockHash: null }
  for (let i = 1; i <= 7; i++) {
    store.saveSession({ ...row, sessionId: `round-test-0${i}`, receivedAt: `2026-12-15T00:00:0${i}.000Z` })
  }
  store.saveSession({ ...row, sessionId: 'menu-test01', receivedAt: '2026-12-15T00:00:08.000Z' })
  const sessionId = 'round-test-07'
  const receivedAt = '2026-12-15T00:00:09.000Z'
  store.saveBatch({ ...row, sessionId, receivedAt, batchId: 'batch-test01', dropped: 0 },
    Array.from({ length: 205 }, (_, i) => ({
      eventId: `event-test-${i}`, sequence: i, level: 'Error', source: 'Game', message: 'ошибка ' + i,
      utc: receivedAt, role: 'host', phase: 'landed', moon: null, seed: null
    })))
  store.saveReport({ sessionId, receivedAt, reportId: 'report-test01', runId: 'run-test01', dayId: 'day-test01',
    body: JSON.stringify({ seed: 22 }) })

  assert.equal((await fetch(base)).status, 401)
  assert.equal((await fetch(base, { headers: { authorization: `Bearer ${writeToken}` } })).status, 401)
  for (const invalid of ['0', '41', '2.5', '2&count=3']) assert.equal((await fetch(base + '?count=' + invalid, auth)).status, 400)
  const response = await fetch(base, auth)
  assert.equal(response.status, 200)
  assert.equal(response.headers.get('content-type'), 'application/zip')
  assert.match(response.headers.get('content-disposition'), /^attachment; filename="cega-logs-.+\.zip"$/)
  assert.match(response.headers.get('cache-control'), /no-store/)
  const files = await extract(Buffer.from(await response.arrayBuffer()))
  const manifest = JSON.parse(files.get('manifest.json'))
  assert.equal(manifest.sessionCount, 5)
  assert.deepEqual(manifest.sessions.map(row => row.sessionId),
    ['round-test-07', 'round-test-06', 'round-test-05', 'round-test-04', 'round-test-03'])
  assert.equal(JSON.parse(files.get('01/session.json')).participants[0].peer_id, 'peer-test01')
  assert.equal(files.get('01/events.ndjson').trimEnd().split('\n').length, 205)
  assert.equal(JSON.parse(files.get('01/reports.ndjson')).report.seed, 22)
  assert.equal(files.get('02/events.ndjson'), '')

  for (const [count, expected] of [[2, 2], [40, 7]]) {
    const result = await fetch(base + '?count=' + count, auth)
    const contents = await extract(Buffer.from(await result.arrayBuffer()))
    assert.equal(JSON.parse(contents.get('manifest.json')).sessionCount, expected)
  }
})
