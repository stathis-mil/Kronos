import path from 'path';
import fs from 'fs';
import { app } from 'electron';
import type Database from 'better-sqlite3';
import { openDatabase } from './database';
import type {
  DocumentEntity,
  DocumentGetResult,
  DocumentListPayload,
  DocumentListResult,
  DocumentMutationResult,
} from '../../shared/ipc';

export function getManagedDocumentsRoot(): string {
  return path.join(app.getPath('userData'), 'documents');
}

export function isPathUnderManagedRoot(absPath: string): boolean {
  const root = path.resolve(getManagedDocumentsRoot());
  const resolved = path.resolve(absPath);
  if (resolved === root) return false;
  const rel = path.relative(root, resolved);
  return Boolean(rel && !rel.startsWith('..') && !path.isAbsolute(rel));
}

function clientExists(db: ReturnType<typeof openDatabase>, clientId: number): boolean {
  return Boolean(db.prepare('SELECT 1 FROM Clients WHERE Id = ?').get(clientId));
}

function mapEntity(r: Record<string, unknown>): DocumentEntity {
  return {
    Id: Number(r.Id),
    ClientId: Number(r.ClientId),
    FileName: String(r.FileName),
    FilePath: String(r.FilePath),
    UploadDate: String(r.UploadDate),
    Description: r.Description == null ? null : String(r.Description),
  };
}

export function documentsList(payload: DocumentListPayload): DocumentListResult {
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
    const lim = Math.min(Math.max(Number(payload.limit ?? 25) || 25, 1), 200);
    const off = Math.max(Number(payload.offset ?? 0) || 0, 0);

    if (raw === '') {
      const total = (
        db.prepare('SELECT COUNT(*) AS c FROM Documents WHERE ClientId = ?').get(clientId) as { c: number }
      ).c;
      const rows = db
        .prepare(
          `SELECT Id, FileName, UploadDate, Description FROM Documents
           WHERE ClientId = ?
           ORDER BY datetime(UploadDate) DESC, Id DESC
           LIMIT ? OFFSET ?`
        )
        .all(clientId, lim, off) as DocumentListResult['rows'];
      return { ok: true, rows, total };
    }

    const pattern = `%${raw}%`;
    const total = (
      db
        .prepare(
          `SELECT COUNT(*) AS c FROM Documents
           WHERE ClientId = ?
             AND (FileName LIKE ? OR IFNULL(Description,'') LIKE ?)`
        )
        .get(clientId, pattern, pattern) as { c: number }
    ).c;

    const rows = db
      .prepare(
        `SELECT Id, FileName, UploadDate, Description FROM Documents
         WHERE ClientId = ?
           AND (FileName LIKE ? OR IFNULL(Description,'') LIKE ?)
         ORDER BY datetime(UploadDate) DESC, Id DESC
         LIMIT ? OFFSET ?`
      )
      .all(clientId, pattern, pattern, lim, off) as DocumentListResult['rows'];

    return { ok: true, rows, total };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, rows: [], total: 0, error: msg };
  }
}

export function documentsGet(id: number): DocumentGetResult {
  try {
    if (!Number.isFinite(id) || id < 1) return { ok: false, error: 'invalid' };
    const db = openDatabase();
    const r = db.prepare('SELECT * FROM Documents WHERE Id = ?').get(id) as
      | Record<string, unknown>
      | undefined;
    if (!r) return { ok: false, error: 'not_found' };
    return { ok: true, document: mapEntity(r) };
  } catch (e) {
    return { ok: false, error: e instanceof Error ? e.message : String(e) };
  }
}

export function documentsInsertWithDb(
  db: Database.Database,
  clientId: number,
  displayFileName: string,
  storedAbsolutePath: string,
  description: string | null
): { ok: true; id: number } | { ok: false; error: 'invalid' | 'client_not_found' } {
  try {
    if (!Number.isFinite(clientId) || clientId < 1 || !displayFileName.trim() || !storedAbsolutePath.trim()) {
      return { ok: false, error: 'invalid' };
    }
    if (!clientExists(db, clientId)) {
      return { ok: false, error: 'client_not_found' };
    }

    const r = db
      .prepare(
        `INSERT INTO Documents (ClientId, FileName, FilePath, Description)
         VALUES (@ClientId, @FileName, @FilePath, @Description)`
      )
      .run({
        ClientId: clientId,
        FileName: displayFileName.trim(),
        FilePath: storedAbsolutePath,
        Description: description,
      });

    return { ok: true, id: Number(r.lastInsertRowid) };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function documentsInsertDb(
  clientId: number,
  displayFileName: string,
  storedAbsolutePath: string,
  description: string | null
): { ok: true; id: number } | { ok: false; error: 'invalid' | 'client_not_found' } {
  return documentsInsertWithDb(openDatabase(), clientId, displayFileName, storedAbsolutePath, description);
}

export function documentsUpdateRow(
  id: number,
  fileName: string,
  description: string | null
): DocumentMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1 || !fileName.trim()) return { ok: false, error: 'invalid' };
    const db = openDatabase();
    const r = db
      .prepare(`UPDATE Documents SET FileName = @FileName, Description = @Description WHERE Id = @Id`)
      .run({
        Id: id,
        FileName: fileName.trim(),
        Description: description,
      });
    if (r.changes === 0) return { ok: false, error: 'not_found' };
    return { ok: true };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function documentsDeleteRow(id: number): DocumentMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1) return { ok: false, error: 'invalid' };
    const db = openDatabase();
    const row = db.prepare('SELECT FilePath FROM Documents WHERE Id = ?').get(id) as
      | { FilePath: string }
      | undefined;
    if (!row) return { ok: false, error: 'not_found' };

    if (isPathUnderManagedRoot(row.FilePath)) {
      try {
        fs.unlinkSync(row.FilePath);
      } catch (e) {
        const code =
          e && typeof e === 'object' && 'code' in e ? String((e as NodeJS.ErrnoException).code) : '';
        if (code !== 'ENOENT') return { ok: false, error: 'unlink_failed' };
      }
    }

    db.prepare('DELETE FROM Documents WHERE Id = ?').run(id);
    return { ok: true };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function documentsGetOpenableAbsolutePath(id: number):
  | { ok: true; path: string }
  | {
      ok: false;
      error: 'invalid' | 'not_found' | 'path_not_managed' | 'file_missing';
    } {
  const g = documentsGet(id);
  if (!g.ok || !g.document) {
    if (!Number.isFinite(id) || id < 1 || g.error === 'invalid') {
      return { ok: false, error: 'invalid' };
    }
    return { ok: false, error: 'not_found' };
  }
  const p = g.document.FilePath;
  if (!isPathUnderManagedRoot(p)) {
    return { ok: false, error: 'path_not_managed' };
  }
  if (!fs.existsSync(p)) {
    return { ok: false, error: 'file_missing' };
  }
  return { ok: true, path: p };
}
