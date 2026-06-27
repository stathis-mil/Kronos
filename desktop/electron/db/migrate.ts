import fs from 'fs';
import path from 'path';
import type Database from 'better-sqlite3';

const metaTable = `
CREATE TABLE IF NOT EXISTS kronos_migrations (
  version TEXT PRIMARY KEY NOT NULL,
  applied_at TEXT NOT NULL DEFAULT (datetime('now'))
);
`;

function versionFromFilename(name: string): string | null {
  const m = /^(\d+)_/.exec(name);
  return m ? m[1] : null;
}

export function runMigrations(db: Database.Database, migrationsDir: string): number {
  if (!fs.existsSync(migrationsDir)) {
    throw new Error(`Migrations directory not found: ${migrationsDir}`);
  }

  db.exec(metaTable);

  const files = fs
    .readdirSync(migrationsDir)
    .filter((f) => f.endsWith('.sql'))
    .sort((a, b) =>
      (versionFromFilename(a) ?? '').localeCompare(versionFromFilename(b) ?? '', undefined, { numeric: true })
    );

  let applied = 0;
  const has = db.prepare('SELECT 1 FROM kronos_migrations WHERE version = ?');

  for (const file of files) {
    const v = versionFromFilename(file);
    if (!v) continue;
    if (has.get(v)) continue;

    const full = path.join(migrationsDir, file);
    const sql = fs.readFileSync(full, 'utf8');
    db.exec(sql);
    db.prepare('INSERT INTO kronos_migrations(version) VALUES (?)').run(v);
    applied += 1;
  }

  return applied;
}
