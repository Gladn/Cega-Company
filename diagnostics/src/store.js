import { statSync } from 'node:fs'
import { DatabaseSync } from 'node:sqlite'

function ensureColumn(db, table, column) {
  const columns = db.prepare('PRAGMA table_info(' + table + ')').all()
  if (!columns.some((item) => item.name === column)) db.exec('ALTER TABLE ' + table + ' ADD COLUMN ' + column + ' TEXT')
}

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
    CREATE TABLE IF NOT EXISTS participants (
      session_id TEXT NOT NULL,
      peer_id TEXT NOT NULL,
      role TEXT,
      product_version TEXT,
      lock_hash TEXT,
      client_ip TEXT,
      connected_at TEXT NOT NULL,
      PRIMARY KEY (session_id, peer_id)
    );
    CREATE TABLE IF NOT EXISTS installs (
      install_id TEXT PRIMARY KEY,
      token_hash TEXT NOT NULL UNIQUE,
      created_at TEXT NOT NULL,
      revoked INTEGER NOT NULL DEFAULT 0
    );
    CREATE INDEX IF NOT EXISTS events_received ON events (received_at);
    CREATE INDEX IF NOT EXISTS events_session ON events (session_id, received_at);
    CREATE INDEX IF NOT EXISTS participants_session ON participants (session_id);
  `)
  ensureColumn(db, 'sessions', 'client_ip')
  ensureColumn(db, 'batches', 'client_ip')
  ensureColumn(db, 'events', 'fingerprint')
  db.exec('CREATE INDEX IF NOT EXISTS events_fingerprint ON events (fingerprint)')
  const insertBatch = db.prepare(`INSERT INTO batches (batch_id, session_id, peer_id, received_at, event_count, dropped, client_ip)
    VALUES (?, ?, ?, ?, ?, ?, ?) ON CONFLICT(batch_id) DO NOTHING`)
  const insertEvent = db.prepare(`INSERT OR IGNORE INTO events (
      event_id, session_id, peer_id, batch_id, sequence, level, source, message, utc, role, phase, moon, seed, received_at, fingerprint
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`)
  const upsertSession = db.prepare(`INSERT INTO sessions (session_id, peer_id, role, product_version, lock_hash, created_at, client_ip)
    VALUES (?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(session_id) DO UPDATE SET
      role = CASE WHEN sessions.role = 'host' THEN sessions.role ELSE COALESCE(excluded.role, sessions.role) END,
      product_version = COALESCE(excluded.product_version, sessions.product_version),
      lock_hash = COALESCE(excluded.lock_hash, sessions.lock_hash),
      client_ip = CASE WHEN excluded.role = 'host' THEN COALESCE(excluded.client_ip, sessions.client_ip) ELSE COALESCE(sessions.client_ip, excluded.client_ip) END`)
  const upsertParticipant = db.prepare(`INSERT INTO participants (session_id, peer_id, role, product_version, lock_hash, client_ip, connected_at)
    VALUES (?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(session_id, peer_id) DO UPDATE SET
      role = COALESCE(excluded.role, participants.role),
      product_version = COALESCE(excluded.product_version, participants.product_version),
      lock_hash = COALESCE(excluded.lock_hash, participants.lock_hash),
      client_ip = COALESCE(excluded.client_ip, participants.client_ip)`)
  const insertReport = db.prepare(`INSERT INTO reports (report_id, session_id, run_id, day_id, received_at, body)
    VALUES (?, ?, ?, ?, ?, ?) ON CONFLICT(report_id) DO NOTHING`)
  return {
    saveInstall(installId, tokenHash, createdAt) {
      const existing = db.prepare('SELECT install_id FROM installs WHERE install_id = ?').get(installId)
      if (existing) return false
      db.prepare('INSERT INTO installs (install_id, token_hash, created_at, revoked) VALUES (?, ?, ?, 0)').run(installId, tokenHash, createdAt)
      return true
    },
    findInstall(tokenHash) {
      return db.prepare('SELECT install_id, revoked FROM installs WHERE token_hash = ?').get(tokenHash) || null
    },
    saveSession(row) {
      upsertSession.run(row.sessionId, row.peerId, row.role, row.productVersion, row.lockHash, row.receivedAt, row.clientIp || null)
      if (row.peerId) upsertParticipant.run(row.sessionId, row.peerId, row.role, row.productVersion, row.lockHash, row.clientIp || null, row.receivedAt)
    },
    saveBatch(row, events) {
      let stored = 0
      db.exec('BEGIN')
      try {
        upsertSession.run(row.sessionId, row.peerId, row.role || null, row.productVersion || null, null, row.receivedAt, row.clientIp || null)
        upsertParticipant.run(row.sessionId, row.peerId, row.role || null, row.productVersion || null, null, row.clientIp || null, row.receivedAt)
        const batch = insertBatch.run(row.batchId, row.sessionId, row.peerId, row.receivedAt, events.length, row.dropped, row.clientIp || null)
        if (batch.changes === 0) {
          db.exec('COMMIT')
          return { duplicate: true, stored: 0 }
        }
        for (const event of events) {
          const result = insertEvent.run(
            event.eventId, row.sessionId, row.peerId, row.batchId, event.sequence, event.level, event.source,
            event.message, event.utc, event.role, event.phase, event.moon, event.seed, row.receivedAt, event.fingerprint || null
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
    status() {
      const sessions = db.prepare('SELECT COUNT(*) AS n FROM sessions').get().n
      const events = db.prepare('SELECT COUNT(*) AS n FROM events').get().n
      const batches = db.prepare('SELECT COUNT(*) AS n FROM batches').get().n
      let dbBytes = 0
      if (path !== ':memory:') {
        try { dbBytes = statSync(path).size } catch { dbBytes = 0 }
      }
      return { sessions, events, batches, dbBytes }
    },
    listSessions(limit) {
      return db.prepare(`SELECT session_id, peer_id, role, product_version, lock_hash, created_at, client_ip
        FROM sessions ORDER BY created_at DESC LIMIT ?`).all(limit)
    },
    getSession(sessionId) {
      const session = db.prepare('SELECT * FROM sessions WHERE session_id = ?').get(sessionId)
      if (!session) return null
      const events = db.prepare(`SELECT event_id, peer_id, level, source, message, utc, role, phase, moon, seed, received_at
        FROM events WHERE session_id = ? ORDER BY received_at DESC LIMIT 200`).all(sessionId)
      const reports = db.prepare(`SELECT report_id, run_id, day_id, received_at FROM reports
        WHERE session_id = ? ORDER BY received_at DESC LIMIT 50`).all(sessionId)
      const participants = db.prepare(`SELECT peer_id, role, product_version, client_ip, connected_at
        FROM participants WHERE session_id = ? ORDER BY connected_at`).all(sessionId)
      const groups = db.prepare(`SELECT fingerprint, MIN(level) AS level, MIN(source) AS source, COUNT(*) AS repeats, COUNT(DISTINCT peer_id) AS peers
        FROM events WHERE session_id = ? AND fingerprint IS NOT NULL GROUP BY fingerprint ORDER BY repeats DESC LIMIT 20`).all(sessionId)
      return { session, participants, events, reports, groups }
    },
    purgeOlderThan(iso, keepSessions = 40) {
      const events = db.prepare('DELETE FROM events WHERE received_at < ?').run(iso)
      const batches = db.prepare('DELETE FROM batches WHERE received_at < ?').run(iso)
      const reports = db.prepare('DELETE FROM reports WHERE received_at < ?').run(iso)
      const sessions = db.prepare('DELETE FROM sessions WHERE created_at < ?').run(iso)
      const stale = db.prepare('SELECT session_id FROM sessions ORDER BY created_at DESC LIMIT -1 OFFSET ?').all(keepSessions)
      const dropEvents = db.prepare('DELETE FROM events WHERE session_id = ?')
      const dropBatches = db.prepare('DELETE FROM batches WHERE session_id = ?')
      const dropReports = db.prepare('DELETE FROM reports WHERE session_id = ?')
      const dropParticipants = db.prepare('DELETE FROM participants WHERE session_id = ?')
      const dropSession = db.prepare('DELETE FROM sessions WHERE session_id = ?')
      for (const row of stale) {
        dropEvents.run(row.session_id)
        dropBatches.run(row.session_id)
        dropReports.run(row.session_id)
        dropParticipants.run(row.session_id)
        dropSession.run(row.session_id)
      }
      db.prepare('DELETE FROM participants WHERE session_id NOT IN (SELECT session_id FROM sessions)').run()
      return { events: events.changes, batches: batches.changes, reports: reports.changes, sessions: sessions.changes + stale.length }
    },
    close() { db.close() }
  }
}
