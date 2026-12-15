import test from 'node:test'
import assert from 'node:assert/strict'
import { mkdtempSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { fingerprintV2, readExtra } from '../src/event-fields.js'
import { openStore } from '../src/store.js'

function fail(status, code) {
  const error = new Error(code)
  error.status = status
  throw error
}

test('structured navmesh fields stay distinct and finite', () => {
  const left = fingerprintV2({ eventType: 'NavMesh.UnreadableMesh', message: 'Source mesh Cylinder.002 is skipped', stack: 'at Builder.Collect' })
  const right = fingerprintV2({ eventType: 'NavMesh.UnreadableMesh', message: 'Source mesh Cylinder.003 is skipped', stack: 'at Builder.Collect' })
  const wrapped = fingerprintV2({ eventType: 'NavMesh.UnreadableMesh', message: 'Source mesh Cylinder.002 is skipped', stack: 'wrapper dynamic-method Other' })
  assert.notEqual(left, right)
  assert.notEqual(left, wrapped)
  const extra = readExtra({
    schemaVersion: 2,
    eventType: 'NavMesh.UnreadableMesh',
    stack: 'not provided',
    detail: { meshName: 'AirFilterThing', isReadable: null, reportedUnreadable: true }
  }, fail)
  assert.equal(extra.eventType, 'NavMesh.UnreadableMesh')
  assert.equal(JSON.parse(extra.detail).isReadable, null)
  assert.throws(() => readExtra({ eventType: 'NavMesh.UnreadableMesh', detail: { durationMs: Infinity } }, fail), /invalid_number/)
  assert.throws(() => readExtra({ eventType: 'bad type' }, fail), /invalid_event_type/)
})

test('old database gains the detail columns without dropping rows', () => {
  const dir = mkdtempSync(path.join(tmpdir(), 'cega-log-'))
  const file = path.join(dir, 'diag.sqlite')
  const first = openStore(file)
  first.saveSession({ sessionId: 'session-00123456', peerId: 'peer-00123456', role: 'host', productVersion: '1.92', lockHash: null, receivedAt: '2026-12-15T00:00:00Z' })
  const legacy = first.saveBatch({
    batchId: 'batch-001234567890', sessionId: 'session-00123456', peerId: 'peer-00123456', receivedAt: '2026-12-15T00:00:01Z', dropped: 0
  }, [{ eventId: 'event-001234567890', sequence: 1, level: 'Error', source: 'Unity Log', message: 'old', utc: '2026-12-15T00:00:01Z', repeats: 1 }])
  assert.equal(legacy.stored, 1)
  const again = openStore(file)
  const modern = again.saveBatch({
    batchId: 'batch-009999999999', sessionId: 'session-00123456', peerId: 'peer-00123456', receivedAt: '2026-12-15T00:00:02Z', dropped: 0
  }, [{
    eventId: 'event-009999999999', sequence: 2, level: 'Error', source: 'Unity Log', message: 'Source mesh AirFilterThing is skipped',
    utc: '2026-12-15T00:00:02Z', repeats: 1, schemaVersion: 2, eventType: 'NavMesh.UnreadableMesh', stack: null,
    detail: '{"meshName":"AirFilterThing","isReadable":null}'
  }])
  assert.equal(modern.stored, 1)
  const rows = again.listEvents('session-00123456', 10, 0)
  assert.equal(rows.length, 2)
  assert.equal(rows[0].event_type, null)
  assert.equal(rows[1].event_type, 'NavMesh.UnreadableMesh')
  assert.match(rows[1].detail, /AirFilterThing/)
})
