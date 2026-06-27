import fs from 'fs';
import path from 'path';
import os from 'os';
import type { BrowserWindow } from 'electron';
import type { OpenDialogOptions, SaveDialogOptions } from 'electron';
import { app, dialog } from 'electron';
import archiver from 'archiver';
import AdmZip from 'adm-zip';
import type Database from 'better-sqlite3';
import { openDatabase, closeDatabase, getDatabaseFilePath } from './db/database';
import { getManagedDocumentsRoot } from './db/documents';
import { resolvedPathUnderRoot } from './client-import';
import type { FullBackupPeekResult, FullBackupPeekSummary, FullBackupResult } from '../shared/ipc';

function isSqliteDbBuffer(b: Buffer): boolean {
  const sig = Buffer.from('SQLite format 3\0');
  return b.length >= sig.length && sig.equals(b.subarray(0, sig.length));
}

function pad2(n: number): string {
  return String(n).padStart(2, '0');
}

function backupZipDefaultName(): string {
  const d = new Date();
  return `kronos_full_backup_${d.getFullYear()}${pad2(d.getMonth() + 1)}${pad2(d.getDate())}_${pad2(d.getHours())}${pad2(d.getMinutes())}${pad2(d.getSeconds())}.zip`;
}

/** Τμήμα διαδρομής από hostname (Ασφαλές για φακέλους). */
function safePathSegment(raw: string, fallback: string): string {
  const t = raw
    .replace(/[<>:"/\\|?*\x00-\x1f]+/g, '_')
    .replace(/^\.+/, '')
    .trim();
  const s = t.slice(0, 80);
  return s || fallback;
}

function suggestedBackupSavePath(): string {
  const docs = app.getPath('documents');
  const host = safePathSegment(os.hostname(), 'PC');
  const dir = path.join(docs, 'Kronos Backups', host);
  try {
    fs.mkdirSync(dir, { recursive: true });
  } catch {
    /* π.χ. απαγορευμένη θέση — ο διάλογος εξακολουθεί να δουλεύει */
  }
  return path.join(dir, backupZipDefaultName());
}

function safeSqliteCount(db: Database.Database, sql: string): number | null {
  try {
    return Number((db.prepare(sql).get() as { c: number }).c);
  } catch {
    return null;
  }
}

function listManagedDocumentsForZip(): { abs: string; relPosix: string }[] {
  const root = getManagedDocumentsRoot();
  if (!fs.existsSync(root)) return [];
  const out: { abs: string; relPosix: string }[] = [];
  function walk(dir: string): void {
    for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
      const p = path.join(dir, ent.name);
      if (ent.isDirectory()) walk(p);
      else if (ent.isFile()) {
        out.push({
          abs: p,
          relPosix: path.relative(root, p).split(path.sep).join('/'),
        });
      }
    }
  }
  walk(root);
  return out;
}

/** Συνοπτικό αντίγραφο μέσω API SQLite backup (συνεπές σελίδων, χωρίς χειροκίνητο WAL copy). */
export async function exportFullBackupZip(parent: BrowserWindow | null): Promise<FullBackupResult> {
  let instance;
  try {
    instance = openDatabase();
  } catch {
    return { ok: false, error: 'db_backup_failed' };
  }

  const tmpDb = path.join(os.tmpdir(), `kronos-full-${process.pid}-${Date.now()}.db`);
  try {
    await instance.backup(tmpDb);
  } catch {
    try {
      fs.unlinkSync(tmpDb);
    } catch {
      /* */
    }
    return { ok: false, error: 'db_backup_failed' };
  }

  const docFiles = listManagedDocumentsForZip();
  let documentsTotalBytes = 0;
  for (const { abs } of docFiles) {
    try {
      documentsTotalBytes += fs.statSync(abs).size;
    } catch {
      /* */
    }
  }

  let dbBackupBytes = 0;
  try {
    dbBackupBytes = fs.statSync(tmpDb).size;
  } catch {
    /* */
  }

  const journalMode = String(instance.pragma('journal_mode', { simple: true }));
  let migrationCount: number | null = null;
  try {
    migrationCount = (instance.prepare('SELECT COUNT(*) AS c FROM kronos_migrations').get() as { c: number })
      .c;
  } catch {
    migrationCount = null;
  }

  const rowCounts = {
    users: safeSqliteCount(instance, 'SELECT COUNT(*) AS c FROM Users'),
    clients: safeSqliteCount(instance, 'SELECT COUNT(*) AS c FROM Clients'),
    obligations: safeSqliteCount(instance, 'SELECT COUNT(*) AS c FROM Obligations'),
    documents: safeSqliteCount(instance, 'SELECT COUNT(*) AS c FROM Documents'),
  };

  const opts: SaveDialogOptions = {
    title: 'Εξαγωγή πλήρους αντιγράφου ασφαλείας (ZIP)',
    defaultPath: suggestedBackupSavePath(),
    filters: [{ name: 'Αρχείο ZIP', extensions: ['zip'] }],
  };

  const { canceled, filePath } = parent
    ? await dialog.showSaveDialog(parent, opts)
    : await dialog.showSaveDialog(opts);

  if (canceled || !filePath) {
    try {
      fs.unlinkSync(tmpDb);
    } catch {
      /* */
    }
    return { ok: false, error: 'cancelled' };
  }

  const exportedAt = new Date().toISOString();
  const metadata = {
    format: 'kronos-desktop-full-backup',
    /** Έκδοση μορφής metadata.json (όχι το σχήμα SQLite). */
    backupMetadataVersion: 2,
    exportedAt,
    app: {
      name: 'kronos-desktop',
      version: app.getVersion(),
      electron: process.versions.electron ?? '',
      node: process.versions.node ?? '',
      platform: process.platform,
    },
    host: {
      hostname: os.hostname(),
    },
    layout: {
      dbFile: 'kronos.db',
      documentsDirectory: 'Documents',
      metadataFile: 'metadata.json',
    },
    database: {
      sqliteBackupBytes: dbBackupBytes,
      journalMode,
      migrationsRecorded: migrationCount,
      rowCounts,
    },
    documentsFolder: {
      fileCount: docFiles.length,
      totalBytes: documentsTotalBytes,
      description:
        'Αντίγραφα αρχείων από τον διαχειριζόμενο φάκελο εγγράφων της εφαρμογής (userData/documents).',
    },
    note: 'Περιέχει kronos.db (υπόμνημα SQLite), metadata.json και φάκελο Documents/. Σε επαναφορά σε άλλο PC τα FilePath στον πίνακα Documents ενημερώνονται αυτόματα.',
  };

  const output = fs.createWriteStream(filePath);
  const archive = archiver('zip', { zlib: { level: 9 } });

  try {
    await new Promise<void>((resolve, reject) => {
      output.on('close', () => resolve());
      output.on('error', reject);
      archive.on('error', reject);
      archive.pipe(output);

      archive.file(tmpDb, { name: 'kronos.db' });
      archive.append(`${JSON.stringify(metadata, null, 2)}\n`, { name: 'metadata.json' });

      for (const { abs, relPosix } of docFiles) {
        archive.file(abs, { name: `Documents/${relPosix}` });
      }

      void archive.finalize();
    });
  } catch {
    try {
      if (fs.existsSync(filePath)) fs.unlinkSync(filePath);
    } catch {
      /* */
    }
    try {
      fs.unlinkSync(tmpDb);
    } catch {
      /* */
    }
    return { ok: false, error: 'zip_failed' };
  }

  try {
    fs.unlinkSync(tmpDb);
  } catch {
    /* */
  }

  return { ok: true, savedPath: filePath };
}

function findDatabaseEntryInZip(zip: AdmZip) {
  for (const name of ['kronos.db', 'taxsystem.db']) {
    const e = zip.getEntry(name);
    if (e && !e.isDirectory) return e;
  }
  return null;
}

function remapDocumentsFilePathsAfterRestore(): void {
  let dbConn;
  try {
    dbConn = openDatabase();
  } catch {
    return;
  }
  const hasTable = dbConn
    .prepare("SELECT 1 FROM sqlite_master WHERE type='table' AND name='Documents' LIMIT 1")
    .get();
  if (!hasTable) return;

  const root = path.resolve(getManagedDocumentsRoot());
  const rows = dbConn.prepare('SELECT Id, ClientId, FilePath FROM Documents').all() as Array<{
    Id: number;
    ClientId: number;
    FilePath: string;
  }>;
  const upd = dbConn.prepare('UPDATE Documents SET FilePath = ? WHERE Id = ?');
  for (const r of rows) {
    const base = path.basename(r.FilePath);
    const nu = path.join(root, String(r.ClientId), base);
    if (fs.existsSync(nu)) upd.run(nu, r.Id);
  }
}

/**
 * Πλήρης επαναφορά από ZIP όπως το WPF: `taxsystem.db` ή desktop `kronos.db` στη ρίζα και `Documents/` (σχετικά paths).
 */
export async function importFullBackupFromZip(parent: BrowserWindow | null): Promise<FullBackupResult> {
  const opts: OpenDialogOptions = {
    title: 'Επαναφορά από πλήρες ZIP αντιγράφου',
    properties: ['openFile'],
    filters: [{ name: 'ZIP backup', extensions: ['zip'] }],
  };

  const { canceled, filePaths } = parent
    ? await dialog.showOpenDialog(parent, opts)
    : await dialog.showOpenDialog(opts);

  if (canceled || !filePaths?.[0]) return { ok: false, error: 'cancelled' };

  const picked = path.resolve(filePaths[0]);

  let zip: AdmZip;
  try {
    zip = new AdmZip(picked);
  } catch {
    return { ok: false, error: 'read_failed' };
  }

  const dbZipEntry = findDatabaseEntryInZip(zip);
  if (!dbZipEntry) return { ok: false, error: 'missing_db' };

  let data: Buffer;
  try {
    data = dbZipEntry.getData();
  } catch {
    return { ok: false, error: 'read_failed' };
  }

  if (!isSqliteDbBuffer(data)) return { ok: false, error: 'not_sqlite' };

  let staged: string | null = null;

  try {
    staged = fs.mkdtempSync(path.join(os.tmpdir(), 'kronos-restore-'));
    const stagedNewDb = path.join(staged, 'new.db');
    fs.writeFileSync(stagedNewDb, data);

    const docsStage = path.join(staged, '_docs');
    fs.mkdirSync(docsStage, { recursive: true });

    for (const entry of zip.getEntries()) {
      if (entry.isDirectory) continue;
      const full = entry.entryName.replace(/\\/g, '/');
      if (!full.startsWith('Documents/')) continue;
      const rel = full.slice('Documents/'.length);
      if (!rel) continue;
      const safe = resolvedPathUnderRoot(docsStage, rel);
      if (!safe) continue;
      fs.mkdirSync(path.dirname(safe), { recursive: true });
      fs.writeFileSync(safe, entry.getData());
    }

    closeDatabase();

    const dbp = getDatabaseFilePath();
    fs.mkdirSync(path.dirname(dbp), { recursive: true });

    for (const suf of ['', '-wal', '-shm', '-journal'] as const) {
      try {
        fs.unlinkSync(dbp + suf);
      } catch {
        /* */
      }
    }

    fs.copyFileSync(stagedNewDb, dbp);

    const docsRoot = getManagedDocumentsRoot();
    try {
      fs.rmSync(docsRoot, { recursive: true, force: true });
    } catch {
      /* */
    }
    fs.mkdirSync(docsRoot, { recursive: true });
    if (fs.existsSync(docsStage)) {
      fs.cpSync(docsStage, docsRoot, { recursive: true });
    }

    openDatabase();
    remapDocumentsFilePathsAfterRestore();
  } catch {
    try {
      openDatabase();
    } catch {
      /* */
    }
    return { ok: false, error: 'restore_failed' };
  } finally {
    if (staged) {
      try {
        fs.rmSync(staged, { recursive: true, force: true });
      } catch {
        /* */
      }
    }
  }

  return { ok: true };
}

function pickMetaNumber(obj: Record<string, unknown> | undefined, key: string): number | undefined {
  if (!obj) return undefined;
  const v = obj[key];
  return typeof v === 'number' && Number.isFinite(v) ? v : undefined;
}

/**
 * Διάλογος επιλογής ZIP και επισκόπηση χωρίς αλλαγή τοπικής βάσης.
 * Μέγεθος εγγράφων: άθροισμα `header.size` (ως ασυμπίευτα)· η βάση ελέγχεται για «SQLite format 3» μόνο αν ≤ ~20 MiB για να μη φορτώνεται γίγας αρχείο στη μνήμη.
 */
export async function peekFullBackupZip(parent: BrowserWindow | null): Promise<FullBackupPeekResult> {
  const opts: OpenDialogOptions = {
    title: 'Προεπισκόπηση ZIP backup',
    properties: ['openFile'],
    filters: [{ name: 'ZIP backup', extensions: ['zip'] }],
  };
  const { canceled, filePaths } = parent
    ? await dialog.showOpenDialog(parent, opts)
    : await dialog.showOpenDialog(opts);
  if (canceled || !filePaths?.[0]) return { ok: false, error: 'cancelled' };

  const picked = path.resolve(filePaths[0]);
  let zip: AdmZip;
  try {
    zip = new AdmZip(picked);
  } catch {
    return { ok: false, error: 'read_failed' };
  }

  let docCount = 0;
  let docBytes = 0;
  for (const e of zip.getEntries()) {
    if (e.isDirectory) continue;
    const full = e.entryName.replace(/\\/g, '/');
    if (full.startsWith('Documents/')) {
      const rel = full.slice('Documents/'.length);
      if (rel) {
        docCount++;
        docBytes += e.header.size;
      }
    }
  }

  const dbEnt = findDatabaseEntryInZip(zip);
  let dbCandidateName: string | undefined;
  if (dbEnt) {
    const seg = dbEnt.entryName.replace(/\\/g, '/').split('/');
    const base = seg.pop();
    if (base) dbCandidateName = base;
  }

  let sqliteHeaderLooksValid: boolean | undefined;
  const maxPeekDbBytes = 20 * 1024 * 1024;
  if (dbEnt && dbEnt.header.size <= maxPeekDbBytes) {
    try {
      const buf = zip.readFile(dbEnt);
      sqliteHeaderLooksValid = Boolean(buf && buf.length >= 16 && isSqliteDbBuffer(buf));
    } catch {
      sqliteHeaderLooksValid = false;
    }
  }

  let metadataPresent = false;
  let format: string | undefined;
  let backupMetadataVersion: number | undefined;
  let exportedAt: string | undefined;
  let appVersion: string | undefined;
  let hostHostname: string | undefined;
  let migrationsRecorded: number | undefined;
  let rowCounts: FullBackupPeekSummary['rowCounts'];
  try {
    const txt = zip.readAsText('metadata.json');
    if (txt.trim()) {
      metadataPresent = true;
      const meta = JSON.parse(txt) as Record<string, unknown>;
      if (typeof meta.format === 'string') format = meta.format;
      if (typeof meta.backupMetadataVersion === 'number') backupMetadataVersion = meta.backupMetadataVersion;
      if (typeof meta.exportedAt === 'string') exportedAt = meta.exportedAt;
      const mp = meta.app as Record<string, unknown> | undefined;
      if (typeof mp?.version === 'string') appVersion = mp.version;
      const mh = meta.host as Record<string, unknown> | undefined;
      if (typeof mh?.hostname === 'string') hostHostname = mh.hostname;
      const database = meta.database as Record<string, unknown> | undefined;
      const mr = database?.migrationsRecorded;
      if (typeof mr === 'number' && Number.isFinite(mr)) migrationsRecorded = mr;
      const rc = database?.rowCounts as Record<string, unknown> | undefined;
      if (rc) {
        rowCounts = {
          users: pickMetaNumber(rc, 'users'),
          clients: pickMetaNumber(rc, 'clients'),
          obligations: pickMetaNumber(rc, 'obligations'),
          documents: pickMetaNumber(rc, 'documents'),
        };
      }
    }
  } catch {
    /* */
  }

  const summary: FullBackupPeekSummary = {
    pickedPath: picked,
    dbPresent: Boolean(dbEnt),
    dbCandidateName,
    dbApproxUncompressedBytes: dbEnt ? dbEnt.header.size : undefined,
    sqliteHeaderLooksValid,
    metadataPresent,
    format,
    backupMetadataVersion,
    exportedAt,
    appVersion,
    hostHostname,
    migrationsRecorded,
    rowCounts,
    documentZipEntriesCount: docCount,
    documentsApproxUncompressedBytes: docBytes,
  };

  return { ok: true, summary };
}

/** Κείμενο για διάλογο (μενού Electron / επεξεργάσιμο χωρίς React). */
function fmtApproxBytesPeek(n: number): string {
  if (!Number.isFinite(n) || n < 0) return '—';
  if (n < 1024) return `${n} B`;
  if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KiB`;
  if (n < 1024 * 1024 * 1024) return `${(n / (1024 * 1024)).toFixed(1)} MiB`;
  return `${(n / (1024 * 1024 * 1024)).toFixed(2)} GiB`;
}

export function formatFullBackupPeekSummaryForDialog(summary: FullBackupPeekSummary): string {
  const lines: string[] = [];
  lines.push(`Αρχείο:\n${summary.pickedPath}`);
  lines.push('');

  if (summary.dbPresent) {
    const sz =
      summary.dbApproxUncompressedBytes != null
        ? ` (~${fmtApproxBytesPeek(summary.dbApproxUncompressedBytes)} ασυμπίεστο, από κεφαλίδα ZIP)`
        : '';
    lines.push(`Βάση στο ZIP: ${summary.dbCandidateName ?? '?'}${sz}`);
  } else {
    lines.push('Βάση στο ZIP: Δεν εντοπίστηκε στη ρίζα (αναμένεται kronos.db ή taxsystem.db).');
  }

  let sqliteLine = 'Επικεφαλίδα SQLite (δειγματικός έλεγχος): ';
  if (!summary.dbPresent) sqliteLine += '—';
  else if (summary.sqliteHeaderLooksValid === true)
    sqliteLine += 'Ναι (οι πρώτοι χαρακτήρες ταιριάζουν με SQLite).';
  else if (summary.sqliteHeaderLooksValid === false)
    sqliteLine += 'Όχι — η επικεφαλίδα δεν ταιριάζει σε γνωστό SQLite.';
  else sqliteLine += 'Δεν ελέγχθηκε (πολύ μεγάλο αρχείο βάσης στο ZIP για γρήγορη ανάγνωση).';
  lines.push(sqliteLine);

  let meta = `metadata.json: ${summary.metadataPresent ? 'Βρέθηκε και διαβάστηκε' : 'Λείπει ή όχι έγκυρο JSON'}`;
  if (summary.format) meta += ` · format «${summary.format}»`;
  if (summary.backupMetadataVersion != null)
    meta += ` · έκδοση metadata ${String(summary.backupMetadataVersion)}`;
  lines.push(meta);

  if (summary.exportedAt) lines.push(`Χρονική σήμανση στο metadata: ${summary.exportedAt}`);

  const appHost: string[] = [];
  if (summary.appVersion) appHost.push(`έκδοση ${summary.appVersion}`);
  if (summary.hostHostname) appHost.push(`hostname ${summary.hostHostname}`);
  if (appHost.length) lines.push(`Εφαρμογή / μηχάνημα: ${appHost.join(' · ')}`);

  if (typeof summary.migrationsRecorded === 'number') {
    lines.push(`Καταγεγραμμένα migrations στην εξαγόμενη βάση: ${String(summary.migrationsRecorded)}`);
  }

  const rc = summary.rowCounts;
  if (rc && [rc.users, rc.clients, rc.obligations, rc.documents].some((v) => typeof v === 'number')) {
    lines.push(
      `Πλήθη ανά πίνακα (metadata): χρήστες=${rc.users ?? '—'}, πελάτες=${rc.clients ?? '—'}, υποχρεώσεις=${rc.obligations ?? '—'}, εγγραφές πίνακα Documents=${rc.documents ?? '—'}`
    );
  }

  lines.push(
    `Αρχεία κάτω από Documents/: ${String(summary.documentZipEntriesCount)} εγγραφές ZIP · εκτίμηση αθροίσματος ασυμπίεστων ~${fmtApproxBytesPeek(summary.documentsApproxUncompressedBytes)} (από κεφαλίδες).`
  );
  lines.push('');
  lines.push('Το πραγματικό μέγεθος του αρχείου ZIP είναι μικρότερο λόγω συμπίεσης.');
  lines.push('');
  lines.push('Δεν τροποποιήθηκαν τοπικά δεδομένα αυτής της εγκατάστασης.');

  return lines.join('\n');
}
