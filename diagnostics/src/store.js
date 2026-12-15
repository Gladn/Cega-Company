import { projectSessionReport } from './report-projection.js'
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
    CREATE INDEX IF NOT EXISTS reports_session ON reports (session_id, received_at);
    CREATE INDEX IF NOT EXISTS participants_session ON participants (session_id);
  `)
  ensureColumn(db, 'sessions', 'client_ip')
  ensureColumn(db, 'batches', 'client_ip')
  ensureColumn(db, 'events', 'fingerprint')
  ensureColumn(db, 'events', 'repeats')
  ensureColumn(db, 'events', 'event_type')
  ensureColumn(db, 'events', 'schema_version')
  ensureColumn(db, 'events', 'stack')
  ensureColumn(db, 'events', 'detail')
  ensureColumn(db, 'events', 'object_key')
  ensureColumn(db, 'events', 'scene')
  ensureColumn(db, 'events', 'frame')
  ensureColumn(db, 'events', 'context_status')
  ensureColumn(db, 'sessions', 'last_activity_at')
  ensureColumn(db, 'installs', 'peer_id')
  ensureColumn(db, 'installs', 'last_seen_at')
  ensureColumn(db, 'sessions', 'host_peer_id')
  ensureColumn(db, 'reports', 'revision')
  ensureColumn(db, 'reports', 'content_hash')
  db.exec('CREATE INDEX IF NOT EXISTS events_fingerprint ON events (fingerprint)')
  const insertBatch = db.prepare(`INSERT INTO batches (batch_id, session_id, peer_id, received_at, event_count, dropped, client_ip)
    VALUES (?, ?, ?, ?, ?, ?, ?) ON CONFLICT(batch_id) DO NOTHING`)
  const insertEvent = db.prepare(`INSERT OR IGNORE INTO events (
      event_id, session_id, peer_id, batch_id, sequence, level, source, message, utc, role, phase, moon, seed, received_at, fingerprint, repeats, event_type, schema_version, stack, detail, object_key, scene, frame, context_status
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`)
  const upsertSession = db.prepare(`INSERT INTO sessions (session_id, peer_id, role, product_version, lock_hash, created_at, client_ip, last_activity_at, host_peer_id)
    VALUES (?, ?, ?, ?, ?, ?, NULL, ?, ?)
    ON CONFLICT(session_id) DO UPDATE SET
      role = CASE WHEN sessions.role = 'host' THEN sessions.role ELSE COALESCE(excluded.role, sessions.role) END,
      product_version = CASE WHEN excluded.role = 'host' THEN COALESCE(excluded.product_version, sessions.product_version) ELSE sessions.product_version END,
      lock_hash = CASE WHEN excluded.role = 'host' THEN COALESCE(excluded.lock_hash, sessions.lock_hash) ELSE sessions.lock_hash END,
      host_peer_id = CASE WHEN excluded.role = 'host' AND (sessions.host_peer_id IS NULL OR sessions.host_peer_id = '') THEN excluded.host_peer_id ELSE sessions.host_peer_id END,
      last_activity_at = excluded.last_activity_at`)
  const upsertParticipant = db.prepare(`INSERT INTO participants (session_id, peer_id, role, product_version, lock_hash, client_ip, connected_at)
    VALUES (?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(session_id, peer_id) DO UPDATE SET
      role = COALESCE(excluded.role, participants.role),
      product_version = COALESCE(excluded.product_version, participants.product_version),
      lock_hash = COALESCE(excluded.lock_hash, participants.lock_hash),
      client_ip = COALESCE(excluded.client_ip, participants.client_ip)`)
  const insertReport = db.prepare(`INSERT INTO reports (report_id, session_id, run_id, day_id, received_at, body, revision, content_hash)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?)`)
  const readReportRow = db.prepare('SELECT revision, content_hash FROM reports WHERE report_id = ?')
  const updateReport = db.prepare(`UPDATE reports SET session_id = ?, run_id = ?, day_id = ?, received_at = ?, body = ?, revision = ?, content_hash = ?
    WHERE report_id = ? AND COALESCE(CAST(revision AS INTEGER), 1) < ?`)
  const raiseRepeats = db.prepare(`UPDATE events SET repeats = ?
    WHERE session_id = ? AND peer_id = ? AND event_id = ? AND COALESCE(CAST(repeats AS INTEGER), 1) < ?`)
  const hostPeer = db.prepare('SELECT host_peer_id, peer_id, role FROM sessions WHERE session_id = ?')
  const exportParticipants = db.prepare(`SELECT peer_id, role, product_version, lock_hash, connected_at
    FROM participants WHERE session_id = ? ORDER BY connected_at, peer_id`)
  const exportEvents = db.prepare(`SELECT event_id, peer_id, batch_id, sequence, level, source, message, utc,
    role, phase, moon, seed, received_at, fingerprint, repeats, event_type, schema_version, stack, detail, object_key, scene, frame, context_status FROM events
    WHERE session_id = ? ORDER BY received_at, event_id, peer_id`)
  const exportReports = db.prepare(`SELECT report_id, run_id, day_id, received_at, body FROM reports
    WHERE session_id = ? ORDER BY received_at, report_id`)
  return {
    saveInstall(installId, tokenHash, peerId, createdAt) {
      const existing = db.prepare('SELECT install_id, revoked FROM installs WHERE install_id = ?').get(installId)
      if (existing && existing.revoked === 1) return 'revoked'
      if (existing) return 'exists'
      db.prepare('INSERT INTO installs (install_id, token_hash, created_at, revoked, peer_id, last_seen_at) VALUES (?, ?, ?, 0, ?, ?)').run(installId, tokenHash, createdAt, peerId, createdAt)
      return 'created'
    },
    findInstall(tokenHash) {
      return db.prepare('SELECT install_id, revoked, peer_id FROM installs WHERE token_hash = ?').get(tokenHash) || null
    },
    touchInstall(installId, seenAt) {
      if (!installId) return
      db.prepare('UPDATE installs SET last_seen_at = ? WHERE install_id = ?').run(seenAt, installId)
    },
    saveSession(row) {
      const host = row.role === 'host' ? row.peerId : null
      upsertSession.run(row.sessionId, row.peerId, row.role, row.productVersion, row.lockHash, row.receivedAt, row.receivedAt, host)
      if (row.peerId) upsertParticipant.run(row.sessionId, row.peerId, row.role, row.productVersion, row.lockHash, null, row.receivedAt)
    },
    saveBatch(row, events) {
      let stored = 0
      db.exec('BEGIN')
      try {
        upsertSession.run(row.sessionId, row.peerId, row.role || null, row.productVersion || null, null, row.receivedAt, row.receivedAt, row.role === 'host' ? row.peerId : null)
        upsertParticipant.run(row.sessionId, row.peerId, row.role || null, row.productVersion || null, null, null, row.receivedAt)
        const batch = insertBatch.run(row.batchId, row.sessionId, row.peerId, row.receivedAt, events.length, row.dropped, null)
        if (batch.changes === 0) {
          db.exec('COMMIT')
          return { duplicate: true, stored: 0 }
        }
        for (const event of events) {
          const repeats = event.repeats || 1
          const result = insertEvent.run(
            event.eventId, row.sessionId, row.peerId, row.batchId, event.sequence ?? null, event.level ?? null, event.source ?? null,
            event.message ?? null, event.utc ?? null, event.role ?? null, event.phase ?? null, event.moon ?? null, event.seed ?? null, row.receivedAt, event.fingerprint || null, repeats,
            event.eventType ?? null, event.schemaVersion == null ? null : String(event.schemaVersion), event.stack ?? null, event.detail ?? null,
            event.objectKey ?? null, event.scene ?? null, event.frame == null ? null : String(event.frame), event.contextStatus ?? null
          )
          if (result.changes === 0) stored += raiseRepeats.run(repeats, row.sessionId, row.peerId, event.eventId, repeats).changes
          else stored += result.changes
        }
        db.exec('COMMIT')
      } catch (error) {
        db.exec('ROLLBACK')
        throw error
      }
      return { duplicate: false, stored }
    },
    reportWriteAllowed(sessionId, peerId) {
      const session = hostPeer.get(sessionId)
      if (!session || !peerId) return false
      if (session.host_peer_id) return session.host_peer_id === peerId
      return session.peer_id === peerId
    },
    saveReport(row) {
      const revision = Math.max(1, Number(row.revision) || 1)
      const hash = row.contentHash || null
      const existing = readReportRow.get(row.reportId)
      if (!existing) {
        insertReport.run(row.reportId, row.sessionId, row.runId, row.dayId, row.receivedAt, row.body, String(revision), hash)
        return { duplicate: false, revision }
      }
      const prior = Number(existing.revision) || 1
      if (revision < prior) return { duplicate: true, stale: true, revision: prior }
      if (revision === prior) {
        if (hash && existing.content_hash && hash !== existing.content_hash) return { conflict: true, revision: prior }
        return { duplicate: true, revision: prior }
      }
      const updated = updateReport.run(row.sessionId, row.runId, row.dayId, row.receivedAt, row.body, String(revision), hash, row.reportId, revision)
      if (updated.changes === 0) return { duplicate: true, stale: true, revision: prior }
      return { duplicate: false, updated: true, revision }
    },
    readExportSnapshot(limit) {
      db.exec('BEGIN')
      try {
        const sessions = db.prepare(`SELECT session_id, peer_id, role, product_version, lock_hash, created_at, last_activity_at, host_peer_id
          FROM sessions WHERE session_id NOT LIKE 'menu-%' ORDER BY created_at DESC, session_id DESC LIMIT ?`).all(limit)
        const copied = sessions.map((session) => ({
          session,
          participants: exportParticipants.all(session.session_id),
          events: exportEvents.all(session.session_id),
          reports: exportReports.all(session.session_id).map(({ body, ...metadata }) => ({ ...metadata, report: projectSessionReport(JSON.parse(body)) }))
        }))
        db.exec('COMMIT')
        return { generatedAt: new Date().toISOString(), sessions: copied }
      } catch (error) {
        try { db.exec('ROLLBACK') } catch { /* already closed */ }
        throw error
      }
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
    listGameSessionsForExport(limit) {
      return db.prepare(`SELECT session_id, peer_id, role, product_version, lock_hash, created_at, last_activity_at
        FROM sessions WHERE session_id NOT LIKE 'menu-%' ORDER BY created_at DESC, session_id DESC LIMIT ?`).all(limit)
    },
    listExportParticipants(sessionId) { return exportParticipants.all(sessionId) },
    iterateExportEvents(sessionId) { return exportEvents.iterate(sessionId) },
    *iterateExportReports(sessionId) {
      for (const { body, ...metadata } of exportReports.iterate(sessionId)) {
        yield { ...metadata, report: projectSessionReport(JSON.parse(body)) }
      }
    },
    listEvents(sessionId, limit, offset) {
      return db.prepare(`SELECT event_id, peer_id, level, source, message, utc, repeats, fingerprint, received_at, event_type, schema_version, stack, detail, object_key, scene, frame, context_status
        FROM events WHERE session_id = ? ORDER BY received_at, event_id LIMIT ? OFFSET ?`).all(sessionId, limit, offset)
    },
    getSession(sessionId) {
      const session = db.prepare('SELECT * FROM sessions WHERE session_id = ?').get(sessionId)
      if (!session) return null
      const events = db.prepare(`SELECT event_id, peer_id, level, source, message, utc, role, phase, moon, seed, repeats, received_at, event_type, schema_version, stack, detail, object_key, scene, frame, context_status
        FROM events WHERE session_id = ? ORDER BY received_at DESC LIMIT 200`).all(sessionId)
      const reports = db.prepare(`SELECT report_id, run_id, day_id, received_at FROM reports
        WHERE session_id = ? ORDER BY received_at DESC LIMIT 50`).all(sessionId)
      const participants = db.prepare(`SELECT peer_id, role, product_version, client_ip, connected_at
        FROM participants WHERE session_id = ? ORDER BY connected_at`).all(sessionId)
      const groups = db.prepare(`SELECT fingerprint, MIN(level) AS level, MIN(source) AS source, SUM(COALESCE(repeats, 1)) AS repeats, COUNT(DISTINCT peer_id) AS peers
        FROM events WHERE session_id = ? AND fingerprint IS NOT NULL GROUP BY fingerprint ORDER BY repeats DESC LIMIT 20`).all(sessionId)
      return { session, participants, events, reports, groups }
    },
    purgeOlderThan(iso, keepSessions = 40) {
      const events = db.prepare('DELETE FROM events WHERE received_at < ?').run(iso)
      const batches = db.prepare('DELETE FROM batches WHERE received_at < ?').run(iso)
      const reports = db.prepare('DELETE FROM reports WHERE received_at < ?').run(iso)
      const sessions = db.prepare('DELETE FROM sessions WHERE COALESCE(last_activity_at, created_at) < ?').run(iso)
      const installCutoff = new Date(Date.now() - 90 * 24 * 60 * 60 * 1000).toISOString()
      db.prepare('DELETE FROM installs WHERE revoked = 0 AND COALESCE(last_seen_at, created_at) < ?').run(installCutoff)
      const stale = db.prepare(`SELECT session_id FROM sessions
        WHERE session_id NOT LIKE 'menu-%'
        ORDER BY COALESCE(last_activity_at, created_at) DESC LIMIT -1 OFFSET ?`).all(keepSessions)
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
