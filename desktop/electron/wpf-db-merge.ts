import fs from 'fs';
import path from 'path';
import crypto from 'crypto';
import Database from 'better-sqlite3';
import { runMigrations } from './db/migrate';

/** Στήλες πίνακα Clients όπως στο `001_initial_schema.sql` (καμία επιπλέον στήλη WPF). */
const CLIENT_INSERT_COLS = [
  'Name',
  'AFM',
  'Email',
  'Phone',
  'Phone2',
  'Cellphone',
  'JobAddress',
  'JobCity',
  'JobPostcode',
  'HomeAddress',
  'HomeCity',
  'HomePostcode',
  'Address',
  'DOY',
  'Job',
  'AMKA',
  'IBAN',
  'Bank',
  'Notes',
  'CreatedAt',
] as const;

/** Σταθερός τύπος τιμών ανά ανάγνωση από legacy (μπορεί να λείπουν στήλες σε παλιά builds). */
type ClientLegacyRow = Record<string, unknown> & {
  Id: number;
};

function tableColumnNames(db: Database.Database, table: 'Clients' | 'Obligations'): Set<string> {
  const escaped = table.replace(/'/g, "''");
  const rows = db.prepare(`PRAGMA table_info('${escaped}')`).all() as {
    name: string;
  }[];
  return new Set(rows.map((r) => r.name));
}

function ensureUsersCompatColumns(dest: Database.Database): void {
  const table = dest.prepare(`SELECT 1 FROM sqlite_master WHERE type='table' AND name='Users'`).get();
  if (!table) return;
  const have = (dest.prepare(`PRAGMA table_info('Users')`).all() as { name: string }[]).map((r) => r.name);

  function add(columnName: string, sqlTypeDefault: string): void {
    if (have.some((n) => n === columnName)) return;
    dest.exec(`ALTER TABLE Users ADD COLUMN ${columnName} ${sqlTypeDefault}`);
    have.push(columnName);
  }

  add('MustChangePassword', 'INTEGER NOT NULL DEFAULT 0');
  add('PasswordChangedAt', 'TEXT');
  add('FailedLoginCount', 'INTEGER NOT NULL DEFAULT 0');
  add('LockoutUntilUtc', 'TEXT');
}

function nz(s: unknown): string {
  if (s == null || s === '') return '';
  return String(s).trim();
}

function nzOrNull(v: unknown): string | null {
  const x = nz(v);
  return x === '' ? null : x;
}

function resolveLegacyDocPath(filePathStored: unknown, legacyDocsRoot: string): string | null {
  const raw = nz(filePathStored);
  if (!raw) return null;
  const norm = raw.replace(/\//g, path.sep);

  const candidates: string[] = [];

  if (path.isAbsolute(norm)) candidates.push(path.normalize(norm));
  if (!path.isAbsolute(norm)) {
    candidates.push(path.join(legacyDocsRoot, norm.replace(/^[\\/]+/, '')));
  }
  candidates.push(path.join(legacyDocsRoot, path.basename(norm)));

  try {
    const relToDocs =
      legacyDocsRoot && norm.toLowerCase().startsWith(path.normalize(legacyDocsRoot).toLowerCase())
        ? path.relative(legacyDocsRoot, norm)
        : null;
    if (relToDocs && relToDocs !== '' && !relToDocs.startsWith('..')) {
      candidates.push(path.join(legacyDocsRoot, relToDocs));
    }
  } catch {
    /* */
  }

  candidates.push(path.join(legacyDocsRoot, norm));

  for (const p of candidates) {
    try {
      if (p && fs.existsSync(p) && fs.statSync(p).isFile()) return path.resolve(p);
    } catch {
      /* */
    }
  }

  return null;
}

export type WpfDbMergeOpts = {
  legacyDbPath: string;
  /** Π.χ. `%LOCALAPPDATA%\\Kronos\\Documents` */
  legacyDocsRoot: string;
  destDbPath: string;
  /** Π.χ. Electron `userData`/documents */
  destDocsRoot: string;
  /** Εκτός κονσόλας τι θα διαγραφεί ή θα αντιγραφεί χωρίς εγγραφή. */
  dryRun?: boolean;
  /** Αν το dest έχει ήδη πελάτες, επέτρεψε διαγραφή Clients/Obligations/Documents και πλήρη αντικατάσταση από legacy. */
  forceWipe?: boolean;
};

export type WpfDbMergeSummary = {
  ok: boolean;
  dryRun: boolean;
  legacyClients: number;
  legacyObligations: number;
  legacyDocumentsRows: number;
  documentsCopied: number;
  documentsSkippedMissingFile: number;
  destHadClientsBefore: number;
  wiped: boolean;
  error?: string;
};

export function mergeWpfSqliteIntoKronosDesktop(opts: WpfDbMergeOpts): WpfDbMergeSummary {
  const dryRun = Boolean(opts.dryRun);
  const defaults: Omit<WpfDbMergeSummary, 'error'> & { error?: string } = {
    ok: false,
    dryRun,
    legacyClients: 0,
    legacyObligations: 0,
    legacyDocumentsRows: 0,
    documentsCopied: 0,
    documentsSkippedMissingFile: 0,
    destHadClientsBefore: 0,
    wiped: false,
  };

  if (!fs.existsSync(opts.legacyDbPath)) {
    return { ...defaults, error: `Η παλιά βάση δεν βρέθηκε: ${opts.legacyDbPath}` };
  }

  let src!: Database.Database;
  let dest!: Database.Database;

  try {
    src = new Database(opts.legacyDbPath, { readonly: true, fileMustExist: true });

    defaults.legacyClients = Number(
      (src.prepare('SELECT COUNT(*) AS c FROM Clients').get() as { c: number }).c
    );
    defaults.legacyObligations = Number(
      (src.prepare('SELECT COUNT(*) AS c FROM Obligations').get() as { c: number }).c
    );
    defaults.legacyDocumentsRows = Number(
      (src.prepare('SELECT COUNT(*) AS c FROM Documents').get() as { c: number }).c
    );

    dest = new Database(opts.destDbPath);
    dest.pragma('journal_mode = WAL');

    const migrationsDir = path.join(__dirname, 'db', 'migrations');
    runMigrations(dest, migrationsDir);
    ensureUsersCompatColumns(dest);

    defaults.destHadClientsBefore = Number(
      (dest.prepare('SELECT COUNT(*) AS c FROM Clients').get() as { c: number }).c
    );

    if (defaults.destHadClientsBefore > 0 && !opts.forceWipe) {
      return {
        ...defaults,
        error:
          'Ο στόχος έχει ήδη πελάτες. Τρέξε με --force-wipe αν θες να διαγραφούν ΟΛΟΙ οι πελάτες/υποχρεώσεις/έγγραφα για πλήρη αντικατάσταση από την παλιά βάση.',
      };
    }

    if (dryRun) {
      return { ...defaults, ok: true, wiped: defaults.destHadClientsBefore > 0 };
    }

    const srcClientCols = tableColumnNames(src, 'Clients');
    const placeholders = CLIENT_INSERT_COLS.filter((c) => srcClientCols.has(c));

    dest.pragma('foreign_keys = OFF');
    dest.transaction(() => {
      dest.prepare('DELETE FROM Documents').run();
      dest.prepare('DELETE FROM Obligations').run();
      dest.prepare('DELETE FROM Clients').run();

      const clientsAll = src.prepare('SELECT * FROM Clients ORDER BY Id ASC').all() as ClientLegacyRow[];

      if (!placeholders.length) {
        throw new Error('Η legacy βάση δεν διαθέτει τις αναμενόμενες στήλες πίνακα Clients.');
      }

      const colListJoined = placeholders.join(', ');
      const ph = placeholders.map(() => '?').join(', ');
      const insClient = dest.prepare(
        `INSERT INTO Clients (Id, ${colListJoined}) VALUES (?${ph ? `, ${ph}` : ''})`
      );

      const pickVals = (row: Record<string, unknown>): unknown[] =>
        placeholders.map((c) => {
          const v = row[c];
          if (typeof v === 'string') return nzOrNull(v) ?? null;
          if (typeof v === 'number' || typeof v === 'bigint') return v;
          if (v == null) return null;
          return String(v);
        });

      for (const row of clientsAll) {
        const id = Number(row.Id);
        if (!Number.isFinite(id) || id < 1) continue;
        insClient.run(id, ...pickVals(row));
      }

      type ObRow = Record<string, unknown> & {
        Id?: unknown;
        ClientId?: unknown;
        Title?: unknown;
        Category?: unknown;
        DueDate?: unknown;
        Status?: unknown;
        Notes?: unknown;
        CreatedAt?: unknown;
      };

      const obCols = tableColumnNames(src, 'Obligations');
      const obligations = src.prepare('SELECT * FROM Obligations ORDER BY Id').all() as ObRow[];

      if (obCols.has('CreatedAt')) {
        const stm =
          dest.prepare(`INSERT INTO Obligations (Id, ClientId, Title, Category, DueDate, Status, Notes, CreatedAt)
            VALUES (@Id, @ClientId, @Title, @Category, @DueDate, @Status, @Notes, @CreatedAt)`);
        for (const r of obligations) {
          const id = Number(r.Id);
          if (!Number.isFinite(id) || id < 1) continue;
          stm.run({
            Id: id,
            ClientId: Number(r.ClientId),
            Title: nz(r.Title) || '?',
            Category: nz(r.Category) || 'Άλλο',
            DueDate: String(r.DueDate ?? ''),
            Status: nz(r.Status) || 'pending',
            Notes: nzOrNull(r.Notes),
            CreatedAt:
              r.CreatedAt == null
                ? new Date().toISOString().slice(0, 19).replace('T', ' ')
                : String(r.CreatedAt),
          });
        }
      } else {
        const stmNoCreated = dest.prepare(`
          INSERT INTO Obligations (Id, ClientId, Title, Category, DueDate, Status, Notes)
          VALUES (@Id, @ClientId, @Title, @Category, @DueDate, @Status, @Notes)`);
        for (const r of obligations) {
          const id = Number(r.Id);
          if (!Number.isFinite(id) || id < 1) continue;
          stmNoCreated.run({
            Id: id,
            ClientId: Number(r.ClientId),
            Title: nz(r.Title) || '?',
            Category: nz(r.Category) || 'Άλλο',
            DueDate: String(r.DueDate ?? ''),
            Status: nz(r.Status) || 'pending',
            Notes: nzOrNull(r.Notes),
          });
        }
      }

      defaults.wiped = true;

      fs.mkdirSync(opts.destDocsRoot, { recursive: true });

      const docs = src
        .prepare(
          'SELECT Id, ClientId, FileName, FilePath, UploadDate, Description FROM Documents ORDER BY Id'
        )
        .all() as {
        Id?: unknown;
        ClientId: unknown;
        FileName?: unknown;
        FilePath?: unknown;
        UploadDate?: unknown;
        Description?: unknown;
      }[];

      const insDoc =
        dest.prepare(`INSERT INTO Documents (ClientId, FileName, FilePath, UploadDate, Description)
        VALUES (@ClientId, @FileName, @FilePath, @UploadDate, @Description)`);

      for (const d of docs) {
        const cid = Number(d.ClientId);
        const fileName = nz(d.FileName);
        if (!Number.isFinite(cid) || cid < 1 || !fileName) {
          defaults.documentsSkippedMissingFile++;
          continue;
        }

        const resolved = resolveLegacyDocPath(d.FilePath, opts.legacyDocsRoot);
        if (!resolved) {
          defaults.documentsSkippedMissingFile++;
          continue;
        }

        const clientDir = path.join(opts.destDocsRoot, String(cid));
        fs.mkdirSync(clientDir, { recursive: true });

        const ext = path.extname(fileName);
        const destBasename = crypto.randomUUID() + (ext ? ext : '');
        const destAbs = path.join(clientDir, destBasename);

        fs.copyFileSync(resolved, destAbs);

        const uploadAt =
          d.UploadDate == null
            ? new Date().toISOString().slice(0, 19).replace('T', ' ')
            : String(d.UploadDate);

        insDoc.run({
          ClientId: cid,
          FileName: fileName,
          FilePath: path.resolve(destAbs),
          UploadDate: uploadAt,
          Description: d.Description == null ? null : String(d.Description),
        });
        defaults.documentsCopied++;
      }
    })();
    dest.pragma('foreign_keys = ON');

    return {
      ok: true,
      dryRun: false,
      legacyClients: defaults.legacyClients,
      legacyObligations: defaults.legacyObligations,
      legacyDocumentsRows: defaults.legacyDocumentsRows,
      documentsCopied: defaults.documentsCopied,
      documentsSkippedMissingFile: defaults.documentsSkippedMissingFile,
      destHadClientsBefore: defaults.destHadClientsBefore,
      wiped: defaults.wiped,
    };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return {
      ok: false,
      dryRun,
      legacyClients: defaults.legacyClients,
      legacyObligations: defaults.legacyObligations,
      legacyDocumentsRows: defaults.legacyDocumentsRows,
      documentsCopied: defaults.documentsCopied,
      documentsSkippedMissingFile: defaults.documentsSkippedMissingFile,
      destHadClientsBefore: defaults.destHadClientsBefore,
      wiped: defaults.wiped,
      error: msg,
    };
  } finally {
    try {
      src?.close();
    } catch {
      /* */
    }
    try {
      dest?.close();
    } catch {
      /* */
    }
  }
}
