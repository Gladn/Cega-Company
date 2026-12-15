import { Readable } from 'node:stream'
import { pipeline } from 'node:stream/promises'
import yazl from 'yazl'

export async function sendSessionArchive(res, store, count) {
  const snapshot = store.readExportSnapshot(count)
  const sessions = snapshot.sessions
  const generatedAt = snapshot.generatedAt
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
    schemaVersion: 2,
    generatedAt,
    snapshot: generatedAt,
    complete: true,
    requestedSessions: count,
    sessionCount: sessions.length,
    sessions: sessions.map(({ session }, i) => ({
      folder: String(i + 1).padStart(2, '0'), sessionId: session.session_id, createdAt: session.created_at
    }))
  }, 'manifest.json')
  for (const [i, copied] of sessions.entries()) {
    const folder = String(i + 1).padStart(2, '0')
    addJson({ session: copied.session, participants: copied.participants }, `${folder}/session.json`)
    addRows(`${folder}/events.ndjson`, () => copied.events)
    addRows(`${folder}/reports.ndjson`, () => copied.reports)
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
