import assert from 'node:assert/strict'
import test from 'node:test'
import { openStore } from '../src/store.js'

test('repeats stay inside one session and peer', () => {
  const store = openStore(':memory:')
  const base = { role: 'host', productVersion: '1.97', lockHash: null, dropped: 0, receivedAt: '2026-12-15T00:00:00.000Z' }
  store.saveBatch({ ...base, batchId: 'batch-a', sessionId: 'session-aaa', peerId: 'peer-a' }, [
    { eventId: 'event-same', sequence: 1, repeats: 2, level: 'Error', source: 'Game', message: 'boom' }
  ])
  store.saveBatch({ ...base, batchId: 'batch-b', sessionId: 'session-bbb', peerId: 'peer-b' }, [
    { eventId: 'event-same', sequence: 1, repeats: 2, level: 'Error', source: 'Game', message: 'boom' }
  ])
  store.saveBatch({ ...base, batchId: 'batch-c', sessionId: 'session-aaa', peerId: 'peer-a' }, [
    { eventId: 'event-same', sequence: 1, repeats: 5, level: 'Error', source: 'Game', message: 'boom' }
  ])
  assert.equal(Number(store.getSession('session-aaa').events[0].repeats), 5)
  assert.equal(Number(store.getSession('session-bbb').events[0].repeats), 2)
  store.close()
})

test('a newer report revision replaces the old one and an older one does not', () => {
  const store = openStore(':memory:')
  store.saveSession({ sessionId: 'session-host1', peerId: 'peer-host', role: 'host', productVersion: '1.97', lockHash: 'abc', receivedAt: '2026-12-15T00:00:00.000Z' })
  const first = store.saveReport({ reportId: 'report-day', sessionId: 'session-host1', runId: 'run-1', dayId: 'day-1', receivedAt: '2026-12-15T00:00:01.000Z', body: '{"n":1}', revision: 1, contentHash: 'aaa' })
  const third = store.saveReport({ reportId: 'report-day', sessionId: 'session-host1', runId: 'run-1', dayId: 'day-1', receivedAt: '2026-12-15T00:00:03.000Z', body: '{"n":3}', revision: 3, contentHash: 'ccc' })
  const older = store.saveReport({ reportId: 'report-day', sessionId: 'session-host1', runId: 'run-1', dayId: 'day-1', receivedAt: '2026-12-15T00:00:02.000Z', body: '{"n":2}', revision: 2, contentHash: 'bbb' })
  const again = store.saveReport({ reportId: 'report-day', sessionId: 'session-host1', runId: 'run-1', dayId: 'day-1', receivedAt: '2026-12-15T00:00:04.000Z', body: '{"n":3}', revision: 3, contentHash: 'ccc' })
  const clash = store.saveReport({ reportId: 'report-day', sessionId: 'session-host1', runId: 'run-1', dayId: 'day-1', receivedAt: '2026-12-15T00:00:05.000Z', body: '{"n":9}', revision: 3, contentHash: 'ddd' })
  assert.equal(first.duplicate, false)
  assert.equal(third.updated, true)
  assert.equal(older.stale, true)
  assert.equal(again.duplicate, true)
  assert.equal(clash.conflict, true)
  assert.equal(store.reportWriteAllowed('session-host1', 'peer-host'), true)
  assert.equal(store.reportWriteAllowed('session-host1', 'peer-other'), false)
  assert.equal(store.reportWriteAllowed('session-missing', 'peer-host'), false)
  store.close()
})

test('client metadata does not replace the host lock', () => {
  const store = openStore(':memory:')
  store.saveSession({ sessionId: 'session-order', peerId: 'peer-client', role: 'client', productVersion: '1.96', lockHash: 'client-lock', receivedAt: '2026-12-15T00:00:00.000Z' })
  store.saveSession({ sessionId: 'session-order', peerId: 'peer-host', role: 'host', productVersion: '1.97', lockHash: 'host-lock', receivedAt: '2026-12-15T00:00:01.000Z' })
  store.saveSession({ sessionId: 'session-order', peerId: 'peer-client', role: 'client', productVersion: '9.99', lockHash: 'later-client', receivedAt: '2026-12-15T00:00:02.000Z' })
  const view = store.getSession('session-order')
  assert.equal(view.session.role, 'host')
  assert.equal(view.session.product_version, '1.97')
  assert.equal(view.session.lock_hash, 'host-lock')
  assert.equal(view.session.host_peer_id, 'peer-host')
  store.close()
})

test('an export snapshot ignores rows written after it starts', () => {
  const store = openStore(':memory:')
  store.saveSession({ sessionId: 'round-snap01', peerId: 'peer-host', role: 'host', productVersion: '1.97', lockHash: null, receivedAt: '2026-12-15T00:00:00.000Z' })
  store.saveBatch({ sessionId: 'round-snap01', peerId: 'peer-host', role: 'host', productVersion: '1.97', batchId: 'batch-snap', dropped: 0, receivedAt: '2026-12-15T00:00:01.000Z' }, [
    { eventId: 'event-snap', sequence: 1, repeats: 1, level: 'Error', source: 'Game', message: 'before' }
  ])
  const snapshot = store.readExportSnapshot(5)
  store.saveBatch({ sessionId: 'round-snap01', peerId: 'peer-host', role: 'host', productVersion: '1.97', batchId: 'batch-after', dropped: 0, receivedAt: '2026-12-15T00:00:02.000Z' }, [
    { eventId: 'event-after', sequence: 2, repeats: 1, level: 'Error', source: 'Game', message: 'after' }
  ])
  assert.equal(snapshot.sessions[0].events.length, 1)
  assert.equal(snapshot.sessions[0].events[0].message, 'before')
  assert.equal(snapshot.complete, undefined)
  store.close()
})
import { projectSessionReport } from '../src/report-projection.js'

test('day reports preserve gameplay fields without exporting player identity', () => {
  const report = {
    Seed: -10,
    Players: { '99999999999999999': { Name: 'Private person', Alive: false, CauseOfDeath: 'Gravity' } },
    MoonInfo: { Name: 'Assurance' },
    PerformanceInfo: { CollectedTotal: 7e2 },
    IndoorSpawns: [{ Enemy: 'Bracken', SpawnPosition: [1, -2, 3] }],
    SpawnedItems: [{ ItemType: 'Shovel', Value: 20 }],
    HazardInfo: { Turrets: 2 },
    GiftBoxesOpened: 4
  }
  const payload = projectSessionReport(report)
  assert.deepEqual(payload.Players, { 'player-1': { Alive: false, CauseOfDeath: 'Gravity' } })
  assert.deepEqual(payload.IndoorSpawns, report.IndoorSpawns)
  assert.deepEqual(payload.SpawnedItems, report.SpawnedItems)
  assert.deepEqual(payload.PerformanceInfo, report.PerformanceInfo)
  assert.deepEqual(payload.MoonInfo, report.MoonInfo)
  assert.equal(payload.Seed, -10)
  assert.equal(payload.HazardInfo, undefined)
  assert.equal(payload.GiftBoxesOpened, undefined)
  assert.deepEqual(projectSessionReport(payload), payload)
})
