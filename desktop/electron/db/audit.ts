import { openDatabase } from './database';
import type { AuditLogListPayload, AuditLogListResult, AuditLogRow } from '../../shared/ipc';

const DETAILS_MAX = 4000;

export function auditLogAppend(
  username: string,
  action: string,
  entityType: string,
  entityId: number | null,
  details: string | null
): void {
  try {
    const db = openDatabase();
    const u = username.trim() || 'anonymous';
    const d = details == null ? null : details.slice(0, DETAILS_MAX);
    db.prepare(
      `INSERT INTO AuditLogs (Username, Action, EntityType, EntityId, Details)
       VALUES (@Username, @Action, @EntityType, @EntityId, @Details)`
    ).run({
      Username: u,
      Action: action,
      EntityType: entityType,
      EntityId: entityId,
      Details: d,
    });
  } catch (e) {
    console.warn('[kronos-audit] append failed', e instanceof Error ? e.message : e);
  }
}

export function auditLogsList(payload: AuditLogListPayload): AuditLogListResult {
  try {
    const raw = (payload.search ?? '').trim().replace(/%/g, '');
    const lim = Math.min(Math.max(Number(payload.limit ?? 50) || 50, 1), 200);
    const off = Math.max(Number(payload.offset ?? 0) || 0, 0);

    const db = openDatabase();

    const mapRow = (r: Record<string, unknown>): AuditLogRow => ({
      Id: Number(r.Id),
      Timestamp: String(r.Timestamp),
      Username: String(r.Username),
      Action: String(r.Action),
      EntityType: String(r.EntityType),
      EntityId:
        r.EntityId == null || r.EntityId === '' || r.EntityId === undefined ? null : Number(r.EntityId),
      Details: r.Details == null ? null : String(r.Details),
    });

    if (raw === '') {
      const total = (db.prepare('SELECT COUNT(*) AS c FROM AuditLogs').get() as { c: number }).c;
      const rawRows = db
        .prepare(
          `SELECT Id, Timestamp, Username, Action, EntityType, EntityId, Details
           FROM AuditLogs
           ORDER BY datetime(Timestamp) DESC, Id DESC
           LIMIT ? OFFSET ?`
        )
        .all(lim, off) as Record<string, unknown>[];
      return { ok: true, rows: rawRows.map(mapRow), total };
    }

    const pattern = `%${raw}%`;
    const total = (
      db
        .prepare(
          `SELECT COUNT(*) AS c FROM AuditLogs
           WHERE Username LIKE ? OR Action LIKE ? OR EntityType LIKE ?
              OR IFNULL(CAST(EntityId AS TEXT),'') LIKE ?
              OR IFNULL(Details,'') LIKE ?`
        )
        .get(pattern, pattern, pattern, pattern, pattern) as { c: number }
    ).c;

    const rawRows = db
      .prepare(
        `SELECT Id, Timestamp, Username, Action, EntityType, EntityId, Details
         FROM AuditLogs
         WHERE Username LIKE ? OR Action LIKE ? OR EntityType LIKE ?
            OR IFNULL(CAST(EntityId AS TEXT),'') LIKE ?
            OR IFNULL(Details,'') LIKE ?
         ORDER BY datetime(Timestamp) DESC, Id DESC
         LIMIT ? OFFSET ?`
      )
      .all(pattern, pattern, pattern, pattern, pattern, lim, off) as Record<string, unknown>[];

    return { ok: true, rows: rawRows.map(mapRow), total };
  } catch (e) {
    return {
      ok: false,
      rows: [],
      total: 0,
      error: e instanceof Error ? e.message : String(e),
    };
  }
}
