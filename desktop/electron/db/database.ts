import fs from 'fs';
import path from 'path';
import { app } from 'electron';
import Database from 'better-sqlite3';
import bcrypt from 'bcryptjs';
import { runMigrations } from './migrate';
import type { ChangePasswordResult, TryLoginResult } from '../../shared/ipc';

let db: Database.Database | null = null;

export function getMigrationsDirectory(): string {
  if (app.isPackaged) {
    return path.join(process.resourcesPath, 'migrations');
  }
  return path.join(__dirname, 'migrations');
}

export function getDatabaseFilePath(): string {
  const dir = path.join(app.getPath('userData'), 'data');
  return path.join(dir, 'kronos.db');
}

export function openDatabase(): Database.Database {
  if (db) return db;

  const file = getDatabaseFilePath();
  fs.mkdirSync(path.dirname(file), { recursive: true });

  const instance = new Database(file);
  instance.pragma('journal_mode = WAL');
  instance.pragma('foreign_keys = ON');

  const applied = runMigrations(instance, getMigrationsDirectory());
  if (applied > 0) {
    console.log(`[kronos-db] Applied ${applied} migration(s)`);
  }

  /** Επαναφορά από παλιό WPF `taxsystem.db` χωρίς όλες τις στήλες των νεότερων migrations. */
  ensureUsersColumnsForLegacyImports(instance);

  seedDefaultAdminIfEmpty(instance);
  db = instance;
  return instance;
}

/** Κλείσιμο σύνδεσης (π.χ. πριν αντικατάσταση αρχείου βάσης από πλήρες restore). */
export function closeDatabase(): void {
  if (!db) return;
  try {
    db.close();
  } catch {
    /* file lock / ήδη κλειστό */
  }
  db = null;
}

export function ensureUsersColumnsForLegacyImports(instance: Database.Database): void {
  const table = instance.prepare(`SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'Users'`).get();
  if (!table) return;

  const have = (instance.prepare(`PRAGMA table_info('Users')`).all() as { name: string }[]).map(
    (r) => r.name
  );

  function add(columnName: string, sqlTypeDefault: string): void {
    if (have.some((n) => n === columnName)) return;
    instance.exec(`ALTER TABLE Users ADD COLUMN ${columnName} ${sqlTypeDefault}`);
    have.push(columnName);
  }

  add('MustChangePassword', 'INTEGER NOT NULL DEFAULT 0');
  add('PasswordChangedAt', 'TEXT');
  add('FailedLoginCount', 'INTEGER NOT NULL DEFAULT 0');
  add('LockoutUntilUtc', 'TEXT');
}

function seedDefaultAdminIfEmpty(instance: Database.Database): void {
  const row = instance.prepare('SELECT COUNT(*) AS c FROM Users').get() as { c: number };
  if (row.c > 0) return;

  const hash = bcrypt.hashSync('admin123', 10);
  const e2e = process.env.KRONOS_E2E === '1';
  const mustChange = e2e ? 0 : 1;
  instance
    .prepare(
      `INSERT INTO Users (Username, PasswordHash, Role, MustChangePassword)
       VALUES (@u, @h, @r, @m)`
    )
    .run({ u: 'admin', h: hash, r: 'admin', m: mustChange });
}

export function getDbStatus(): { path: string; wal: string; fk: number; migrationCount: number } {
  const instance = openDatabase();
  const wal = String(instance.pragma('journal_mode', { simple: true }));
  const fkRow = instance.pragma('foreign_keys', { simple: true });
  const fk = typeof fkRow === 'number' ? fkRow : Number(fkRow);
  const migrationCount = (
    instance.prepare('SELECT COUNT(*) AS c FROM kronos_migrations').get() as { c: number }
  ).c;
  return { path: getDatabaseFilePath(), wal, fk, migrationCount };
}

export function tryLogin(username: string, password: string): TryLoginResult {
  const u = username.trim();
  if (!u || !password) {
    return { success: false, reason: 'invalid' };
  }

  const instance = openDatabase();
  const user = instance
    .prepare(
      `SELECT Id, PasswordHash, MustChangePassword, FailedLoginCount, LockoutUntilUtc
       FROM Users WHERE Username = ?`
    )
    .get(u) as
    | {
        Id: number;
        PasswordHash: string;
        MustChangePassword: number;
        FailedLoginCount: number;
        LockoutUntilUtc: string | null;
      }
    | undefined;

  if (!user) {
    return { success: false, reason: 'bad_credentials' };
  }

  if (user.LockoutUntilUtc) {
    const until = new Date(user.LockoutUntilUtc);
    if (!Number.isNaN(until.getTime()) && until.getTime() > Date.now()) {
      return { success: false, reason: 'locked' };
    }
  }

  const ok = bcrypt.compareSync(password, user.PasswordHash);
  if (!ok) {
    const next = (user.FailedLoginCount ?? 0) + 1;
    const maxFail = 5;
    if (next >= maxFail) {
      const until = new Date(Date.now() + 15 * 60 * 1000).toISOString();
      instance
        .prepare(`UPDATE Users SET FailedLoginCount = 0, LockoutUntilUtc = ? WHERE Id = ?`)
        .run(until, user.Id);
    } else {
      instance.prepare(`UPDATE Users SET FailedLoginCount = ? WHERE Id = ?`).run(next, user.Id);
    }
    return { success: false, reason: 'bad_credentials' };
  }

  instance.prepare(`UPDATE Users SET FailedLoginCount = 0, LockoutUntilUtc = NULL WHERE Id = ?`).run(user.Id);

  if (user.MustChangePassword === 1) {
    return { success: true, reason: 'must_change' };
  }
  return { success: true, reason: 'ok' };
}

export function changePassword(
  username: string,
  currentPassword: string,
  newPassword: string
): ChangePasswordResult {
  const u = username.trim();
  const np = newPassword.trim();
  if (!u || !currentPassword || !np) {
    return { ok: false, reason: 'invalid' };
  }
  if (np.length < 8) {
    return { ok: false, reason: 'weak_password' };
  }
  if (np === currentPassword) {
    return { ok: false, reason: 'same_as_old' };
  }

  const instance = openDatabase();
  const user = instance.prepare(`SELECT Id, PasswordHash FROM Users WHERE Username = ?`).get(u) as
    | { Id: number; PasswordHash: string }
    | undefined;

  if (!user) {
    return { ok: false, reason: 'user_not_found' };
  }

  if (!bcrypt.compareSync(currentPassword, user.PasswordHash)) {
    return { ok: false, reason: 'bad_credentials' };
  }

  const hash = bcrypt.hashSync(np, 10);
  instance
    .prepare(`UPDATE Users SET PasswordHash = ?, MustChangePassword = 0 WHERE Id = ?`)
    .run(hash, user.Id);

  return { ok: true };
}
