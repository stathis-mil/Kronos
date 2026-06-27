import bcrypt from 'bcryptjs';
import type {
  UsersAdminCreateResult,
  UsersAdminDeletePayload,
  UsersAdminDeleteResult,
  UsersAdminListResult,
  UsersAdminRow,
  UsersAdminSetPasswordPayload,
  UsersAdminSetPasswordResult,
} from '../../shared/ipc';
import { openDatabase } from './database';

function normalizeRole(r: unknown): string {
  const s = typeof r === 'string' ? r.trim().toLowerCase() : '';
  return s === 'admin' ? 'admin' : 'accountant';
}

/** Ρόλος χρήστη ανά όνομα (όχι απαραίτητα η τρέχουσα σύνοδος). */
export function getUserRole(username: string): string | null {
  const u = username.trim();
  if (!u) return null;
  const db = openDatabase();
  const row = db.prepare(`SELECT Role FROM Users WHERE Username = ?`).get(u) as { Role: string } | undefined;
  return row?.Role ?? null;
}

export function sessionIsAdmin(sessionUsername: string | null): boolean {
  const u = sessionUsername?.trim();
  if (!u) return false;
  return getUserRole(u) === 'admin';
}

export function usersAdminList(): UsersAdminListResult {
  const db = openDatabase();
  const rows = db
    .prepare(
      `SELECT Id, Username, Role, CreatedAt,
              COALESCE(MustChangePassword, 0) AS MustChangePassword
       FROM Users ORDER BY Username ASC`
    )
    .all() as UsersAdminRow[];
  return { ok: true, rows, total: rows.length };
}

export function usersAdminCreate(payload: {
  username: string;
  password: string;
  role: string;
}): UsersAdminCreateResult {
  const name = payload.username.trim();
  const pw = payload.password;
  if (!name || name.length > 255) return { ok: false, error: 'invalid' };
  if (pw.trim().length < 8) return { ok: false, error: 'weak_password' };
  const role = normalizeRole(payload.role);

  const db = openDatabase();
  const clash = db.prepare(`SELECT 1 FROM Users WHERE Username = ?`).get(name);
  if (clash) return { ok: false, error: 'duplicate_username' };

  const hash = bcrypt.hashSync(pw, 10);
  const info = db
    .prepare(
      `INSERT INTO Users (Username, PasswordHash, Role, MustChangePassword)
       VALUES (@u, @h, @r, @m)`
    )
    .run({ u: name, h: hash, r: role, m: role === 'admin' ? 0 : 1 });

  const lastId =
    typeof info.lastInsertRowid === 'bigint' ? Number(info.lastInsertRowid) : Number(info.lastInsertRowid);
  return { ok: true, id: lastId };
}

export function usersAdminDelete(
  actorUsername: string,
  payload: UsersAdminDeletePayload
): UsersAdminDeleteResult {
  const id = payload.id;
  if (!Number.isFinite(id) || id < 1) return { ok: false, error: 'invalid' };

  const db = openDatabase();
  const victim = db.prepare(`SELECT Id, Username, Role FROM Users WHERE Id = ?`).get(id) as
    | { Id: number; Username: string; Role: string }
    | undefined;
  if (!victim) return { ok: false, error: 'not_found' };

  if (victim.Username.trim().toLowerCase() === actorUsername.trim().toLowerCase()) {
    return { ok: false, error: 'cannot_delete_self' };
  }

  const total = (db.prepare(`SELECT COUNT(*) AS c FROM Users`).get() as { c: number }).c;
  if (total <= 1) return { ok: false, error: 'cannot_delete_last_user' };

  const adminCnt = (
    db.prepare(`SELECT COUNT(*) AS c FROM Users WHERE lower(trim(Role)) = 'admin'`).get() as { c: number }
  ).c;
  const victimIsAdmin = victim.Role.trim().toLowerCase() === 'admin';
  if (victimIsAdmin && adminCnt <= 1) {
    return { ok: false, error: 'cannot_delete_last_admin' };
  }

  db.prepare(`DELETE FROM Users WHERE Id = ?`).run(id);
  return { ok: true };
}

export function usersAdminSetPassword(payload: UsersAdminSetPasswordPayload): UsersAdminSetPasswordResult {
  const targetId = payload.userId;
  if (!Number.isFinite(targetId) || targetId < 1) return { ok: false, error: 'invalid' };

  const np = payload.newPassword.trim();
  if (np.length < 8) return { ok: false, error: 'weak_password' };

  const db = openDatabase();
  const row = db.prepare(`SELECT Id FROM Users WHERE Id = ?`).get(targetId) as { Id: number } | undefined;
  if (!row) return { ok: false, error: 'not_found' };

  const hash = bcrypt.hashSync(np, 10);
  const must = payload.mustChangePassword ? 1 : 0;
  db.prepare(`UPDATE Users SET PasswordHash = ?, MustChangePassword = ? WHERE Id = ?`).run(
    hash,
    must,
    targetId
  );
  return { ok: true };
}
