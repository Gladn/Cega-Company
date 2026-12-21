import assert from 'node:assert/strict'
import { mkdtempSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import test from 'node:test'
import { buffer } from 'node:stream/consumers'
import yauzl from 'yauzl'
import { createServer } from '../src/server.js'
import { openStore } from '../src/store.js'

const writeToken = 'write-token-0123456789'
const adminToken = 'admin-token-0123456789'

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
        } catch (caught) { reject(caught) }
      })
    })
    archive.readEntry()
  })
}

test('a typed outcome survives the local API, SQLite and ZIP', async () => {
  const directory = mkdtempSync(path.join(tmpdir(), 'cega-roundtrip-'))
  const store = openStore(path.join(directory, 'diagnostics.sqlite'))
  const server = createServer({ writeToken, adminToken, store, latestVersion: () => '1.113' })
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve))
  const base = `http://127.0.0.1:${server.address().port}`
  try {
    const install = await fetch(base + '/api/v1/diagnostics/installs', {
      method: 'POST',
      headers: { authorization: 'Bearer ' + writeToken, 'content-type': 'application/json' },
      body: JSON.stringify({ installId: 'install-000000000113', peerId: 'peer-00001' })
    })
    const token = (await install.json()).uploadToken
    const postedBody = process.env.CEGA_CSHARP_BATCH
      ? readFileSync(process.env.CEGA_CSHARP_BATCH, 'utf8')
      : JSON.stringify({
        batchId: 'batch-000113',
        sessionId: 'session-000113',
        peerId: 'peer-00001',
        productVersion: '1.113',
        dropped: 0,
        events: [{
          eventId: 'event-000113',
          sequence: 1,
          level: 'Info',
          source: 'CEGA',
          message: 'voice stage selected',
          utc: '2026-12-16T00:00:00Z',
          schemaVersion: 2,
          eventType: 'Mimic.MemoryApplied',
          detail: { operationId: 'mem-1', action: 'pause', note: '76561198000000000' }
        }]
      })
    const posted = await fetch(base + '/api/v1/diagnostics/batches', {
      method: 'POST',
      headers: { authorization: 'Bearer ' + token, 'content-type': 'application/json' },
      body: postedBody
    })
    assert.equal(posted.status, 200)
    const view = await fetch(base + '/api/v1/admin/sessions/session-000113', {
      headers: { authorization: 'Bearer ' + adminToken }
    })
    const saved = await view.json()
    const savedText = JSON.stringify(saved.events)
    const marker = process.env.CEGA_CSHARP_BATCH ? 'baboon-route' : 'mem-1'
    assert.equal(savedText.includes(marker), true)
    if (!process.env.CEGA_CSHARP_BATCH) {
      const detail = JSON.parse(saved.events[0].detail)
      assert.equal(detail.operationId, 'mem-1')
      assert.equal(detail.action, 'pause')
      assert.equal(JSON.stringify(detail).includes('76561198000000000'), false)
    } else {
      const readDetail = (event) => typeof event.detail === 'string' ? JSON.parse(event.detail) : event.detail
      const binding = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'b-42-1' && detail.stage === 'AddBindingsClientRpc')
      const drag = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'b-42-1' && detail.stage === 'position_observed')
      const warning = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'b-42-1' && detail.stage === 'network_transform')
      assert.equal(binding.bound, true)
      assert.equal(binding.held, false)
      assert.equal(drag.distance, 1)
      assert.equal(drag.playerPos, '1.0:-2.0:3.0')
      assert.equal(warning.stackMatch, false)
      assert.equal(warning.reasonCode, 'recent_unattributed')
      assert.equal(savedText.includes('price_mismatch'), true)
      assert.equal(savedText.includes('bait-1'), true)
      const memory = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'memory-7' && detail.reasonCode === 'readback')
      assert.equal(memory.action, 'crouch')
      assert.equal(memory.profileRevision, 12)
      assert.equal(memory.donorRef, 'd-2')
      assert.equal(memory.actorRef, 'a-3')
      const lease = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'horror-lease')
      const voice = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'voice-7')
      assert.equal(lease.plannedPulses, 4)
      assert.equal(lease.actualPulses, 4)
      assert.equal(lease.completed, 1)
      assert.equal(lease.cancelled, 0)
      assert.equal(lease.expired, 0)
      assert.equal(lease.poolCapacity, 4)
      assert.equal(lease.held, 0)
      assert.equal(lease.free, 4)
      assert.equal(voice.packetEpoch, 1)
      assert.equal(voice.currentEpoch, 2)
      const camera = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'cam-42')
      assert.equal(camera.trigger, 'death')
      assert.equal(camera.revision, 7)
      assert.equal(camera.terminal, true)
      assert.equal(camera.reason, 'hdrp_callback')
      const played = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'voice-match')
      assert.equal(played.requestedBoostDb, 1)
      assert.equal(played.appliedBoostDb, 1)
      assert.equal(played.inputPeak, 0.2)
      assert.equal(played.referenceVerified, false)
      assert.equal(played.headroomLimited, false)
      const fear = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'fear-read')
      assert.equal(fear.readStatus, 'Ready')
      assert.equal(fear.scaleVerified, false)
      const intensity = saved.events.map(readDetail).find((detail) => detail && detail.operationId === 'horror-intensity')
      assert.equal(intensity.reason, 'intensity_unavailable')
      assert.equal(intensity.sampleCount, 4)
      const mood = saved.events.map(readDetail).find((detail) => detail && typeof detail.operationId === 'string' && detail.operationId.startsWith('horror-window') && detail.captured === 5)
      assert.equal(mood.expectedSamples, 15)
      assert.equal(mood.missed, 10)
      assert.equal(mood.samplingCoverage, 0.3333)
      assert.equal(mood.totalCoverage, 0.3333)
      assert.equal(mood.fearStart, 0.1)
      assert.equal(mood.fearEnd, 0.9)
      assert.equal(mood.fearMean, 0.5)
      assert.equal(mood.fearRise, 0)
      assert.equal(mood.insanityStart, 10)
      assert.equal(mood.insanityEnd, 90)
      assert.equal(mood.insanityMean, 50)
      assert.equal(mood.intensityMean, 0.5)
      assert.equal(mood.intensityMax, 0.9)
      assert.equal(mood.windowId, 0)
      assert.equal(mood.windowStartMs, 0)
      assert.equal(mood.windowEndMs, 15000)
      assert.equal(typeof mood.windowId, 'number')
      assert.equal(typeof mood.windowStartMs, 'number')
      assert.equal(typeof mood.windowEndMs, 'number')
      assert.equal(typeof mood.captured, 'number')
      assert.equal(mood.bundle.fearNormStart, 0.1)
      assert.equal(mood.bundle.fearNormEnd, 0.9)
      assert.equal(mood.bundle.insanityMin, 10)
      assert.equal(mood.bundle.insanityMax, 90)
      assert.equal(mood.bundle.insanityRise, 0)
      assert.equal(mood.bundle.insanityDecay, 0)
      assert.equal(mood.bundle.fearTotalCoverage, 0.3333)
      assert.equal(mood.bundle.insanityTotalCoverage, 0.3333)
      assert.equal(mood.bundle.intensityCoverage, 1)
      assert.equal(mood.clock.segmentId, 0)
      assert.equal(mood.clock.roundGeneration, 1)
      assert.equal(mood.clock.unknownMs, 10000)
      assert.equal(mood.fearStart !== null && mood.bundle.fearNormMean !== undefined, true)
    }
    const zip = await fetch(base + '/api/v1/admin/sessions/archive.zip', {
      headers: { authorization: 'Bearer ' + adminToken }
    })
    assert.equal(zip.status, 200)
    const files = await extract(Buffer.from(await zip.arrayBuffer()))
    const lines = [...files.values()].filter((text) => text.includes(marker))
    assert.equal(lines.length > 0, true)
    const archive = lines.join('\n')
    assert.equal(archive.includes('76561198000000000'), false)
    if (process.env.CEGA_CSHARP_BATCH) {
      const eventFile = [...files.entries()].find(([name]) => name.endsWith('events.ndjson'))
      assert.equal(eventFile != null, true)
      const packed = eventFile[1].trim().split('\n').map((line) => JSON.parse(line)).map((row) => {
        const detail = typeof row.detail === 'string' ? JSON.parse(row.detail) : row.detail
        return detail
      }).find((detail) => detail && typeof detail.operationId === 'string' && detail.operationId.startsWith('horror-window') && detail.captured === 5)
      assert.equal(packed.expectedSamples, 15)
      assert.equal(packed.missed, 10)
      assert.equal(packed.fearEnd, 0.9)
      assert.equal(packed.insanityStart, 10)
      assert.equal(packed.intensityMean, 0.5)
      assert.equal(packed.intensityMax, 0.9)
      assert.equal(packed.windowId, 0)
      assert.equal(packed.windowStartMs, 0)
      assert.equal(packed.windowEndMs, 15000)
      assert.equal(typeof packed.windowEndMs, 'number')
      assert.equal(packed.bundle.fearNormEnd, 0.9)
      assert.equal(packed.bundle.insanityMax, 90)
      assert.equal(packed.bundle.fearTotalCoverage, 0.3333)
      assert.equal(packed.clock.unknownMs, 10000)
      assert.equal(packed.clock.segmentId, 0)
      assert.equal(archive.includes('plannedPulses'), true)
      assert.equal(archive.includes('currentEpoch'), true)
      assert.equal(archive.includes('requestedBoostDb'), true)
    }
  } finally {
    await new Promise((resolve) => server.close(resolve))
    store.close()
  }
})
