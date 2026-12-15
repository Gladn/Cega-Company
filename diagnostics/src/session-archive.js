import { Readable } from 'node:stream'
import { pipeline } from 'node:stream/promises'
import yazl from 'yazl'

export async function sendSessionArchive(res, store, count) {
  const sessions = store.listGameSessionsForExport(count)
  const generatedAt = new Date().toISOString()
  const filename = `cega-logs-${generatedAt.replace(/[:.]/g, '-')}.zip`
  const zip = new yazl.ZipFile()
  let input
  zip.on('error', error => zip.outputStream.destroy(error))
  zip.outputStream.once('close', () => input?.destroy())

  function addJson(value, name) {
    zip.addBuffer(Buffer.from(JSON.stringify(value, null, 2) + '\n'), name)
  }

  function addRows(name, rows) {
    zip.addReadStreamLazy(name, { compressionLevel: 3 }, callback => {
      input = Readable.from((function* () {
        for (const row of rows()) yield JSON.stringify(row) + '\n'
      })())
      input.once('error', error => zip.outputStream.destroy(error))
      callback(null, input)
    })
  }

  addJson({
    schemaVersion: 1,
    generatedAt,
    requestedSessions: count,
    sessionCount: sessions.length,
    sessions: sessions.map(({ session_id, created_at }, i) => ({
      folder: String(i + 1).padStart(2, '0'), sessionId: session_id, createdAt: created_at
    }))
  }, 'manifest.json')
  for (const [i, session] of sessions.entries()) {
    const folder = String(i + 1).padStart(2, '0')
    const id = session.session_id
    addJson({ session, participants: store.listExportParticipants(id) }, `${folder}/session.json`)
    addRows(`${folder}/events.ndjson`, () => store.iterateExportEvents(id))
    addRows(`${folder}/reports.ndjson`, () => store.iterateExportReports(id))
  }

  res.writeHead(200, {
    'Content-Type': 'application/zip',
    'Content-Disposition': `attachment; filename="${filename}"`,
    'Cache-Control': 'private, no-store',
    'X-Content-Type-Options': 'nosniff'
  })
  const finished = pipeline(zip.outputStream, res)
  zip.end()
  await finished
}
