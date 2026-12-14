import { DatabaseSync } from 'node:sqlite'

export function openStore(path) {
  const db = new DatabaseSync(path)
  db.exec(`
    PRAGMA journal_mode = WAL;
    PRAGMA busy_timeout = 2000;
    CREATE TABLE IF NOT EXISTS batches (
      batch_id TEXT PRIMARY KEY,
      session_id TEXT NOT NULL,
      peer_id TEXT NOT NULL,
      received_at TEXT NOT NULL,
      event_count INTEGER NOT NULL,
      dropped INTEGER NOT NULL
    );
    CREATE TABLE IF NOT EXISTS events (
      event_id TEXT NOT NULL,
      session_id TEXT NOT NULL,
      peer_id TEXT NOT NULL,
      batch_id TEXT NOT NULL,
      sequence INTEGER,
      level TEXT,
      source TEXT,
      message TEXT,
      utc TEXT,
      role TEXT,
      phase TEXT,
      moon TEXT,
      seed INTEGER,
      received_at TEXT NOT NULL,
      PRIMARY KEY (session_id, peer_id, event_id)
    );
    CREATE TABLE IF NOT EXISTS sessions (
      session_id TEXT PRIMARY KEY,
      peer_id TEXT,
      role TEXT,
      product_version TEXT,
      lock_hash TEXT,
      created_at TEXT NOT NULL
    );
    CREATE TABLE IF NOT EXISTS reports (
      report_id TEXT PRIMARY KEY,
      session_id TEXT,
      run_id TEXT NOT NULL,
      day_id TEXT NOT NULL,
      received_at TEXT NOT NULL,
      body TEXT NOT NULL
    );
    CREATE INDEX IF NOT EXISTS events_received ON events (received_at);
  `)
  const insertBatch = db.prepare(`INSERT INTO batches (batch_id, session_id, peer_id, received_at, event_count, dropped)
    VALUES (?, ?, ?, ?, ?, ?) ON CONFLICT(batch_id) DO NOTHING`)
  const insertEvent = db.prepare(`INSERT OR IGNORE INTO events (
      event_id, session_id, peer_id, batch_id, sequence, level, source, message, utc, role, phase, moon, seed, received_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`)
  const upsertSession = db.prepare(`INSERT INTO sessions (session_id, peer_id, role, product_version, lock_hash, created_at)
    VALUES (?, ?, ?, ?, ?, ?)
    ON CONFLICT(session_id) DO UPDATE SET
      peer_id = COALESCE(excluded.peer_id, sessions.peer_id),
      role = COALESCE(excluded.role, sessions.role),
      product_version = COALESCE(excluded.product_version, sessions.product_version),
      lock_hash = COALESCE(excluded.lock_hash, sessions.lock_hash)`)
  const insertReport = db.prepare(`INSERT INTO reports (report_id, session_id, run_id, day_id, received_at, body)
    VALUES (?, ?, ?, ?, ?, ?) ON CONFLICT(report_id) DO NOTHING`)
  return {
    saveSession(row) {
      upsertSession.run(row.sessionId, row.peerId, row.role, row.productVersion, row.lockHash, row.receivedAt)
    },
    saveBatch(row, events) {
      let stored = 0
      db.exec('BEGIN')
      try {
        upsertSession.run(row.sessionId, row.peerId, null, null, null, row.receivedAt)
        const batch = insertBatch.run(row.batchId, row.sessionId, row.peerId, row.receivedAt, events.length, row.dropped)
        if (batch.changes === 0) {
          db.exec('COMMIT')
          return { duplicate: true, stored: 0 }
        }
        for (const event of events) {
          const result = insertEvent.run(
            event.eventId, row.sessionId, row.peerId, row.batchId, event.sequence, event.level, event.source,
            event.message, event.utc, event.role, event.phase, event.moon, event.seed, row.receivedAt
          )
          stored += result.changes
        }
        db.exec('COMMIT')
      } catch (error) {
        db.exec('ROLLBACK')
        throw error
      }
      return { duplicate: false, stored }
    },
    saveReport(row) {
      const result = insertReport.run(row.reportId, row.sessionId, row.runId, row.dayId, row.receivedAt, row.body)
      return { duplicate: result.changes === 0 }
    },
    listSessions(limit) {
      return db.prepare(`SELECT session_id, peer_id, role, product_version, lock_hash, created_at
        FROM sessions ORDER BY created_at DESC LIMIT ?`).all(limit)
    },
    getSession(sessionId) {
      const session = db.prepare('SELECT * FROM sessions WHERE session_id = ?').get(sessionId)
      if (!session) return null
      const events = db.prepare(`SELECT event_id, peer_id, level, source, message, utc, role, phase, moon, seed, received_at
        FROM events WHERE session_id = ? ORDER BY received_at DESC LIMIT 200`).all(sessionId)
      const reports = db.prepare(`SELECT report_id, run_id, day_id, received_at FROM reports
        WHERE session_id = ? ORDER BY received_at DESC LIMIT 50`).all(sessionId)
      return { session, events, reports }
    },
    purgeOlderThan(iso) {
      const events = db.prepare('DELETE FROM events WHERE received_at < ?').run(iso)
      const batches = db.prepare('DELETE FROM batches WHERE received_at < ?').run(iso)
      const reports = db.prepare('DELETE FROM reports WHERE received_at < ?').run(iso)
      const sessions = db.prepare('DELETE FROM sessions WHERE created_at < ?').run(iso)
      return { events: events.changes, batches: batches.changes, reports: reports.changes, sessions: sessions.changes }
    },
    close() { db.close() }
  }
}
