import { openDatabase } from './database';
import type Database from 'better-sqlite3';
import type {
  ObligationEntity,
  ObligationSavePayload,
  ObligationCreateResult,
  ObligationMutationResult,
  ObligationGetResult,
  ObligationListPayload,
  ObligationListResult,
  ObligationUpcomingPayload,
  ObligationUpcomingResult,
  ObligationUpcomingRow,
} from '../../shared/ipc';

function n(s: string | undefined): string | null {
  if (s === undefined) return null;
  const t = s.trim();
  return t === '' ? null : t;
}

function mapRow(r: Record<string, unknown>): ObligationEntity {
  return {
    Id: Number(r.Id),
    ClientId: Number(r.ClientId),
    Title: String(r.Title),
    Category: String(r.Category),
    DueDate: String(r.DueDate),
    Status: String(r.Status),
    Notes: r.Notes == null ? null : String(r.Notes),
    CreatedAt: String(r.CreatedAt),
  };
}

function clientExists(db: ReturnType<typeof openDatabase>, clientId: number): boolean {
  return Boolean(db.prepare('SELECT 1 FROM Clients WHERE Id = ?').get(clientId));
}

export function obligationsList(payload: ObligationListPayload): ObligationListResult {
  try {
    const clientId = Number(payload.clientId);
    if (!Number.isFinite(clientId) || clientId < 1) {
      return { ok: false, rows: [], total: 0, error: 'invalid' };
    }
    const db = openDatabase();
    if (!clientExists(db, clientId)) {
      return { ok: false, rows: [], total: 0, error: 'client_not_found' };
    }

    const raw = (payload.search ?? '').trim().replace(/%/g, '');
    const lim = Math.min(Math.max(Number(payload.limit ?? 30) || 30, 1), 200);
    const off = Math.max(Number(payload.offset ?? 0) || 0, 0);

    if (raw === '') {
      const total = (
        db.prepare('SELECT COUNT(*) AS c FROM Obligations WHERE ClientId = ?').get(clientId) as { c: number }
      ).c;
      const rows = db
        .prepare(
          `SELECT Id, Title, Category, DueDate, Status FROM Obligations
           WHERE ClientId = ?
           ORDER BY date(DueDate) ASC, Id ASC
           LIMIT ? OFFSET ?`
        )
        .all(clientId, lim, off) as ObligationListResult['rows'];

      return { ok: true, rows, total };
    }

    const pattern = `%${raw}%`;
    const total = (
      db
        .prepare(
          `SELECT COUNT(*) AS c FROM Obligations
           WHERE ClientId = ?
             AND (Title LIKE ? OR Category LIKE ? OR IFNULL(Notes,'') LIKE ?)`
        )
        .get(clientId, pattern, pattern, pattern) as { c: number }
    ).c;

    const rows = db
      .prepare(
        `SELECT Id, Title, Category, DueDate, Status FROM Obligations
         WHERE ClientId = ?
           AND (Title LIKE ? OR Category LIKE ? OR IFNULL(Notes,'') LIKE ?)
         ORDER BY date(DueDate) ASC, Id ASC
         LIMIT ? OFFSET ?`
      )
      .all(clientId, pattern, pattern, pattern, lim, off) as ObligationListResult['rows'];

    return { ok: true, rows, total };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, rows: [], total: 0, error: msg };
  }
}

export function obligationsGet(id: number): ObligationGetResult {
  try {
    if (!Number.isFinite(id) || id < 1) {
      return { ok: false, error: 'invalid' };
    }
    const db = openDatabase();
    const r = db.prepare('SELECT * FROM Obligations WHERE Id = ?').get(id) as
      | Record<string, unknown>
      | undefined;
    if (!r) return { ok: false, error: 'not_found' };
    return { ok: true, obligation: mapRow(r) };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, error: msg };
  }
}

export function obligationsInsertWithDb(
  db: Database.Database,
  clientId: number,
  data: ObligationSavePayload
): ObligationCreateResult {
  try {
    if (!Number.isFinite(clientId) || clientId < 1 || !data.Title?.trim?.() || !data.DueDate?.trim?.()) {
      return { ok: false, error: 'invalid' };
    }
    if (!clientExists(db, clientId)) {
      return { ok: false, error: 'client_not_found' };
    }

    const category = data.Category?.trim?.() ? data.Category.trim() : 'Άλλο';
    const status = data.Status?.trim?.() ? data.Status.trim() : 'pending';

    const r = db
      .prepare(
        `INSERT INTO Obligations (ClientId, Title, Category, DueDate, Status, Notes)
         VALUES (@ClientId, @Title, @Category, @DueDate, @Status, @Notes)`
      )
      .run({
        ClientId: clientId,
        Title: data.Title.trim(),
        Category: category,
        DueDate: data.DueDate.trim(),
        Status: status,
        Notes: n(data.Notes),
      });

    return { ok: true, id: Number(r.lastInsertRowid) };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function obligationsCreate(clientId: number, data: ObligationSavePayload): ObligationCreateResult {
  try {
    const db = openDatabase();
    return obligationsInsertWithDb(db, clientId, data);
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function obligationsUpdate(id: number, data: ObligationSavePayload): ObligationMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1 || !data.Title?.trim?.() || !data.DueDate?.trim?.()) {
      return { ok: false, error: 'invalid' };
    }
    const db = openDatabase();
    const exists = db.prepare('SELECT 1 FROM Obligations WHERE Id = ?').get(id);
    if (!exists) return { ok: false, error: 'not_found' };

    const category = data.Category?.trim?.() ? data.Category.trim() : 'Άλλο';
    const status = data.Status?.trim?.() ? data.Status.trim() : 'pending';

    db.prepare(
      `UPDATE Obligations SET Title = @Title, Category = @Category, DueDate = @DueDate, Status = @Status, Notes = @Notes
       WHERE Id = @Id`
    ).run({
      Id: id,
      Title: data.Title.trim(),
      Category: category,
      DueDate: data.DueDate.trim(),
      Status: status,
      Notes: n(data.Notes),
    });

    return { ok: true };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function obligationsDelete(id: number): ObligationMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1) return { ok: false, error: 'invalid' };
    const db = openDatabase();
    const r = db.prepare('DELETE FROM Obligations WHERE Id = ?').run(id);
    if (r.changes === 0) return { ok: false, error: 'not_found' };
    return { ok: true };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

/** Υποχρεώσεις με λήξη έως N ημέρες μπροστά (και παρελθόν) — pending / overdue μόνο. */
export function obligationsUpcoming(payload: ObligationUpcomingPayload): ObligationUpcomingResult {
  try {
    const rawDays = Number(payload.withinDays);
    const days = Number.isFinite(rawDays) ? Math.floor(rawDays) : 14;
    const within = Math.min(Math.max(days, 1), 365);

    const cidRaw = payload.clientId;
    const filterClient =
      cidRaw != null && Number.isFinite(Number(cidRaw)) && Number(cidRaw) >= 1 ? Number(cidRaw) : null;

    const end = new Date();
    end.setHours(12, 0, 0, 0);
    end.setDate(end.getDate() + within);
    const y = end.getFullYear();
    const mo = String(end.getMonth() + 1).padStart(2, '0');
    const da = String(end.getDate()).padStart(2, '0');
    const untilStr = `${String(y)}-${mo}-${da}`;

    const db = openDatabase();

    if (filterClient != null && !clientExists(db, filterClient)) {
      return { ok: false, rows: [], error: 'client_not_found' };
    }

    const baseSql = `
        SELECT o.Id AS ObligationId, o.ClientId, c.Name AS ClientName, c.AFM AS ClientAFM,
               o.Title, o.Category, o.DueDate, o.Status
        FROM Obligations o
        JOIN Clients c ON c.Id = o.ClientId
        WHERE o.Status IN ('pending', 'overdue')
          AND substr(o.DueDate, 1, 10) <= @Until`;

    if (filterClient == null) {
      const rows = db
        .prepare(
          `${baseSql}
         ORDER BY substr(o.DueDate, 1, 10) ASC, o.ClientId ASC, o.Id ASC
         LIMIT 100`
        )
        .all({ Until: untilStr }) as ObligationUpcomingRow[];
      return { ok: true, rows };
    }

    const rows = db
      .prepare(
        `${baseSql}
           AND o.ClientId = @ClientId
         ORDER BY substr(o.DueDate, 1, 10) ASC, o.Id ASC
         LIMIT 100`
      )
      .all({ Until: untilStr, ClientId: filterClient }) as ObligationUpcomingRow[];

    return { ok: true, rows };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, rows: [], error: msg };
  }
}
