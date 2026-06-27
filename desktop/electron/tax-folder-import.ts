import fs from 'fs';
import path from 'path';
import crypto from 'crypto';
import Database from 'better-sqlite3';
import { extractInsertStatements, parseInsertLine, rowObjectFromInsert } from '../shared/mssql-insert-parse';
import { readSqlSsmsExportSync } from '../shared/sql-ssms-export';
import type { TaxSqlFolderImportProgress } from '../shared/ipc';
import { runMigrations } from './db/migrate';
import { ensureUsersColumnsForLegacyImports } from './db/database';

const PROGRESS_INSERT_CLIENT_EVERY = 40;
const PROGRESS_INSERT_DOC_EVERY = 28;
const PROGRESS_INSERT_CAL_EVERY = 50;

function nz(v: unknown): string {
  if (v == null) return '';
  return String(v).trim();
}

function yyyyMmDdFromAny(v: unknown, fallback: string): string {
  const s = nz(v);
  if (!s) return fallback;
  const d = new Date(s);
  if (!Number.isNaN(d.getTime())) return d.toISOString().slice(0, 10);
  const iso = /^(\d{4}-\d{2}-\d{2})/.exec(s);
  return iso?.[1] ?? fallback;
}

function sqlDatetimeFromAny(v: unknown): string {
  const s = nz(v);
  if (!s) return new Date().toISOString().slice(0, 19).replace('T', ' ');
  const d = new Date(s);
  if (!Number.isNaN(d.getTime())) return d.toISOString().slice(0, 19).replace('T', ' ');
  return new Date().toISOString().slice(0, 19).replace('T', ' ');
}

function sanitizeFileStem(name: string, fallback: string): string {
  const t =
    name
      .replace(/[<>:"/\\|?*\x00-\x1f]/g, '_')
      .trim()
      .slice(0, 180) || fallback;
  return t;
}

/** Δημιουργεί τίτλο πίνακα παραγωγής από επώνυμο/ονόματα PARTY. */
function partyDisplayName(row: Record<string, unknown>): string {
  const parts = [nz(row.F_SURNAME_A), nz(row.F_SURNAME_B), nz(row.F_NAME), nz(row.F_TITLE)].filter(Boolean);
  if (parts.length) return parts.join(' ');
  const id = Number(row.ID);
  return Number.isFinite(id) ? `Πελάτης Tax #${String(id)}` : 'Ανώνυμος πελάτης';
}

/** ΑΜΜΥΟ / σύνθετου ΑΦΜ αν λείπει. */
function partyAfm(row: Record<string, unknown>): string {
  let a = nz(row.F_AFM);
  if (!a || a === '-') {
    const id = Number(row.ID);
    a = Number.isFinite(id) ? `ΧΩΡΙΣΑΦΜ-${String(id)}` : `ΧΩΡΙΣΑΦΜ-X`;
  }
  return a;
}

/** ΔΟΥ (κείμενο) από PARTY.F_DOY + πίνακας DOY. */
function resolveDoyText(row: Record<string, unknown>, doyLookup: Map<number, string>): string | null {
  const raw = row.F_DOY;
  if (raw == null || raw === '') return nz(row.F_LOCAL_OFFICE) ? nz(row.F_LOCAL_OFFICE) : null;
  const id = typeof raw === 'number' ? raw : Number(raw);
  if (!Number.isFinite(id) || id === 0) return nz(row.F_LOCAL_OFFICE) || null;
  return doyLookup.get(id) ?? String(id);
}

function loadTableRows(taxFolder: string, dboFileName: string, table: string): Record<string, unknown>[] {
  const fp = path.join(taxFolder, dboFileName);
  if (!fs.existsSync(fp)) return [];

  /** Ο SQL Server SSMS συχνά εξάγει scripts σε Unicode (UTF‑16 LE) — αν το διαβάσουμε ως utf‑8 τα INSERT δεν αναγνωρίζονται. */
  const content = readSqlSsmsExportSync(fp);

  const stmts = extractInsertStatements(content, table);
  const rows: Record<string, unknown>[] = [];
  const errors: string[] = [];

  for (const line of stmts) {
    try {
      const p = parseInsertLine(line.trim(), table);
      if (!p) continue;
      rows.push(rowObjectFromInsert(p));
    } catch (e) {
      const msg = e instanceof Error ? e.message : String(e);
      if (errors.length < 12) errors.push(`[${table}] ${msg}`);
    }
  }
  if (errors.length && table === 'PARTY')
    console.warn('[kronos-tax-import] parse warnings PARTY:', errors.join(' | '));
  return rows;
}

/** Πίνακας DOY / DOC_TYPES: Id → επεξηγήσιμο κείμενο. */
function buildIdDescrMap(rows: Record<string, unknown>[], descrCol = 'DESCR'): Map<number, string> {
  const m = new Map<number, string>();
  for (const r of rows) {
    const id = typeof r.ID === 'number' ? r.ID : Number(r.ID);
    if (!Number.isFinite(id)) continue;
    const d = nz(r[descrCol]);
    if (d) m.set(id, d);
  }
  return m;
}

function documentStatus(doneish: boolean, statusRaw: unknown): string {
  if (doneish) return 'done';
  const sn = typeof statusRaw === 'number' ? statusRaw : Number(statusRaw);
  if (Number.isFinite(sn) && (sn === 2 || sn === 3)) return 'done';
  return 'pending';
}

const CALENDAR_OBLIGATION_ID_BASE = 910_000_000;

export type TaxFolderImportOpts = {
  taxFolder: string;
  destDbPath: string;
  destDocsRoot: string;
  dryRun?: boolean;
  /** Κατά την ανάγνωση / εγγραφή μεγάλων πινάκων (π.χ. για πρόσο UI). */
  onProgress?: (p: TaxSqlFolderImportProgress) => void;
};

export type TaxFolderImportSummary = {
  ok: boolean;
  dryRun: boolean;
  parties: number;
  documentsInserted: number;
  documentBlobFilesWritten: number;
  obligationsDocuments: number;
  obligationsCalendar: number;
  parseWarnings: number;
  wiped: boolean;
  error?: string;
};

/** Πλήρης αντιγραφή: PARTY + DOCUMENTS + ενεργές εγγραφές CALENDAR (αν υπάρχουν) · διαγραφή υπαρχόντων Πελατών/Υποχρεώσεων/Εγγράφων. Πύλες ως απλό κείμενο (όπως ζήτησε ο χρήστης). */
export function mergeTaxExportSqlFolder(opts: TaxFolderImportOpts): TaxFolderImportSummary {
  const dry = Boolean(opts.dryRun);
  function emit(p: TaxSqlFolderImportProgress): void {
    if (!opts.onProgress) return;
    try {
      opts.onProgress(p);
    } catch {
      /* */
    }
  }

  const emptyBase: Omit<TaxFolderImportSummary, 'error'> & { error?: string } = {
    ok: false,
    dryRun: dry,
    parties: 0,
    documentsInserted: 0,
    documentBlobFilesWritten: 0,
    obligationsDocuments: 0,
    obligationsCalendar: 0,
    parseWarnings: 0,
    wiped: false,
  };

  emit({ phase: 'reading_party', current: 0, total: 1, dryRun: dry });
  const partyRows = loadTableRows(opts.taxFolder, 'dbo.PARTY.Table.sql', 'PARTY');
  if (!partyRows.length) {
    return {
      ...emptyBase,
      error: `Δεν βρέθηκαν επεξεργάσιμα INSERT για PARTY (${path.join(opts.taxFolder, 'dbo.PARTY.Table.sql')}). Αν υπάρχουν μόνο εντολές σχήματος χωρίς INSERT με δεδομένα, επανεξάγετε το script με επιλογή που περιλαμβάνει τις γραμμές των πινάκων. Τα Unicode (UTF-16) που εξάγει το SSMS υποστηρίζονται αυτόματα.`,
    };
  }
  emit({ phase: 'reading_party', current: 1, total: 1, dryRun: dry });

  emit({ phase: 'reading_related', current: 0, total: 1, dryRun: dry });
  const doyRows = loadTableRows(opts.taxFolder, 'dbo.DOY.Table.sql', 'DOY');
  const docTypeRows = loadTableRows(opts.taxFolder, 'dbo.DOC_TYPES.Table.sql', 'DOC_TYPES');
  const doyMap = buildIdDescrMap(doyRows);
  const docTypeMap = buildIdDescrMap(docTypeRows);

  const docSqlRows = loadTableRows(opts.taxFolder, 'dbo.DOCUMENTS.Table.sql', 'DOCUMENTS');
  const calRows = loadTableRows(opts.taxFolder, 'dbo.CALENDAR_APPOINMENTS.Table.sql', 'CALENDAR_APPOINMENTS');

  if (dry) {
    return {
      ok: true,
      dryRun: true,
      parties: partyRows.length,
      documentsInserted: docSqlRows.length,
      documentBlobFilesWritten: docSqlRows.filter(
        (r) => r.CUSTOM_FILE instanceof Buffer && (r.CUSTOM_FILE as Buffer).length > 0
      ).length,
      obligationsDocuments: docSqlRows.length,
      obligationsCalendar: calRows.length,
      parseWarnings: 0,
      wiped: true,
    };
  }

  let documentsInserted = 0;
  let documentBlobFilesWritten = 0;
  let obligationsDocuments = 0;
  let obligationsCalendar = 0;

  let dest: Database.Database | undefined;
  try {
    fs.mkdirSync(path.dirname(opts.destDbPath), { recursive: true });
    fs.mkdirSync(opts.destDocsRoot, { recursive: true });

    emit({ phase: 'opening_db', current: 0, total: 1, dryRun: false });
    dest = new Database(opts.destDbPath);
    dest.pragma('journal_mode = WAL');
    emit({ phase: 'opening_db', current: 1, total: 1, dryRun: false });

    const migrationsDir = path.join(__dirname, 'db', 'migrations');
    runMigrations(dest, migrationsDir);
    ensureUsersColumnsForLegacyImports(dest);

    const insParty = dest.prepare(`
      INSERT INTO Clients (
        Id, Name, AFM, Email, Phone, Phone2, Cellphone,
        JobAddress, JobCity, JobPostcode,
        HomeAddress, HomeCity, HomePostcode,
        Address, DOY, Job, AMKA, IBAN, Bank, Notes,
        TaxisUsername, TaxisPassword,
        IntrastatUsername, IntrastatPassword,
        EstateUsername, EstatePassword,
        OAEEUsername, OAEEPassword,
        OAEDUsername, OAEDPassword,
        GEMHUsername, GEMHPassword,
        CloudUsername, KEAOUsername, KEAOPassword,
        CreatedAt
      )
      VALUES (
        @Id, @Name, @AFM, @Email, @Phone, @Phone2, @Cellphone,
        @JobAddress, @JobCity, @JobPostcode,
        @HomeAddress, @HomeCity, @HomePostcode,
        @Address, @DOY, @Job, @AMKA, @IBAN, @Bank, @Notes,
        @TaxisUsername, @TaxisPassword,
        @IntrastatUsername, @IntrastatPassword,
        @EstateUsername, @EstatePassword,
        @OAEEUsername, @OAEEPassword,
        @OAEDUsername, @OAEDPassword,
        @GEMHUsername, @GEMHPassword,
        @CloudUsername, @KEAOUsername, @KEAOPassword,
        @CreatedAt
      )
    `);

    const insObligation = dest.prepare(`
      INSERT INTO Obligations (
        Id, ClientId, Title, Category, DueDate, Status, Notes, CreatedAt
      )
      VALUES (
        @Id, @ClientId, @Title, @Category, @DueDate, @Status, @Notes, @CreatedAt
      )
    `);

    const insDocumentExplicitId = dest.prepare(`
      INSERT INTO Documents (Id, ClientId, FileName, FilePath, UploadDate, Description)
      VALUES (@Id, @ClientId, @FileName, @FilePath, @UploadDate, @Description)
    `);

    dest.pragma('foreign_keys = OFF');
    emit({
      phase: 'wiping_legacy',
      current: 0,
      total: 1,
      dryRun: false,
    });
    dest.transaction(() => {
      dest!.prepare('DELETE FROM Documents').run();
      dest!.prepare('DELETE FROM Obligations').run();
      dest!.prepare('DELETE FROM Clients').run();

      emit({
        phase: 'wiping_legacy',
        current: 1,
        total: 1,
        dryRun: false,
      });

      const nowCt = sqlDatetimeFromAny(null);
      const nPartyTot = partyRows.length;

      emit({ phase: 'insert_clients', current: 0, total: partyRows.length, dryRun: false });

      let partyIdxForProgress = 0;
      for (const row of partyRows) {
        const id = typeof row.ID === 'number' ? row.ID : Number(row.ID);
        partyIdxForProgress++;
        const shouldEmitProgress =
          nPartyTot <= 1 ||
          partyIdxForProgress === 1 ||
          partyIdxForProgress === nPartyTot ||
          partyIdxForProgress % PROGRESS_INSERT_CLIENT_EVERY === 0;
        if (shouldEmitProgress) {
          emit({
            phase: 'insert_clients',
            current: partyIdxForProgress,
            total: partyRows.length,
            dryRun: false,
          });
        }

        if (!Number.isFinite(id) || id < 1) continue;

        const name = partyDisplayName(row);
        const afm = partyAfm(row);

        insParty.run({
          Id: id,
          Name: name,
          AFM: afm,
          Email: null,
          Phone: nz(row.F_JOB_PHONE1) ? nz(row.F_JOB_PHONE1) : null,
          Phone2: nz(row.F_JOB_PHONE2) ? nz(row.F_JOB_PHONE2) : null,
          Cellphone: nz(row.F_HOME_CELLPHONE) ? nz(row.F_HOME_CELLPHONE) : null,
          JobAddress: nz(row.F_JOB_ADDRESS) || null,
          JobCity: nz(row.F_JOB_CITY) || null,
          JobPostcode: nz(row.F_JOB_POSTCODE) || null,
          HomeAddress: nz(row.F_HOME_ADDRESS) || null,
          HomeCity: nz(row.F_HOME_CITY) || null,
          HomePostcode: nz(row.F_HOME_POSTCODE) || null,
          Address: nz(row.F_HOME_ADDRESS || row.F_JOB_ADDRESS) || null,
          DOY: resolveDoyText(row, doyMap),
          Job: nz(row.F_JOB).slice(0, 512) || null,
          AMKA: nz(row.F_AMKA) || null,
          IBAN: nz(row.F_IBAN) || null,
          Bank: nz(row.F_BANK) || null,
          Notes: nz(row.F_NOTES) || null,

          TaxisUsername: nz(row.TAXIS_USERNAME) || null,
          TaxisPassword: nz(row.TAXIS_PASSWORD) || null,
          IntrastatUsername: nz(row.F_INTRASTAT_USRNAME) || null,
          IntrastatPassword: nz(row.F_INTRASTAT_PWRD) || null,
          EstateUsername: nz(row.F_ESTATE_USRNAME) || null,
          EstatePassword: nz(row.F_ESTATE_PWRD) || null,
          OAEEUsername: nz(row.F_OAEE_USRNAME) || null,
          OAEEPassword: nz(row.F_OAEE_PWRD) || null,
          OAEDUsername: nz(row.F_OAED_USERNAME) || null,
          OAEDPassword: nz(row.F_OAED_PSWD) || null,
          GEMHUsername: nz(row.F_GEMH_USERNAME) || null,
          GEMHPassword: nz(row.F_GEMH_PWRD) || null,
          CloudUsername: nz(row.F_CLOUD_USERNAME) || null,
          KEAOUsername: nz(row.F_KEAO_USERNAME) || null,
          KEAOPassword: nz(row.F_KEAO_PSWD) || null,
          CreatedAt: nowCt,
        });
      }

      const docProgTotal = Math.max(1, docSqlRows.length);
      emit({ phase: 'insert_documents', current: 0, total: docProgTotal, dryRun: false });

      let docIdxForProgress = 0;
      for (const drow of docSqlRows) {
        docIdxForProgress++;
        const shouldEmitProgress =
          docSqlRows.length <= 1 ||
          docIdxForProgress === 1 ||
          docIdxForProgress === docSqlRows.length ||
          docIdxForProgress % PROGRESS_INSERT_DOC_EVERY === 0;
        if (shouldEmitProgress) {
          emit({
            phase: 'insert_documents',
            current: docIdxForProgress,
            total: docProgTotal,
            dryRun: false,
          });
        }

        const docId = typeof drow.ID === 'number' ? drow.ID : Number(drow.ID);
        const partyId = typeof drow.PARTY_ID === 'number' ? (drow.PARTY_ID as number) : Number(drow.PARTY_ID);
        if (!Number.isFinite(docId) || docId < 1 || !Number.isFinite(partyId) || partyId < 1) continue;

        const ex = dest!.prepare('SELECT 1 FROM Clients WHERE Id = ?').get(partyId);
        if (!ex) continue;

        const docYearRaw = drow.DOC_YEAR;
        const docYear = typeof docYearRaw === 'number' ? docYearRaw : Number(docYearRaw);
        const y = Number.isFinite(docYear) ? docYear : new Date().getFullYear();
        const typeIdRaw = drow.DOC_TYPE_ID;
        const typeId = typeof typeIdRaw === 'number' ? typeIdRaw : Number(typeIdRaw);
        const typeDescr =
          Number.isFinite(typeId) && docTypeMap.has(typeId!)
            ? (docTypeMap.get(typeId!) as string)
            : `Έντυπο #${String(typeId)}`;

        const doneish = Boolean(drow.DATE_COMPLETED ?? drow.DATE_PAYED);
        const st = documentStatus(doneish, drow.STATUS);

        const due = yyyyMmDdFromAny(
          drow.DATE_SEND ?? drow.DATE_COMPLETED ?? drow.DATE_PAYED ?? drow.DATE_CREATED,
          `${String(y)}-12-31`
        );

        const title = `${typeDescr} (${String(y)})`;
        const notesParts = [
          nz(drow.COMMENTS),
          typeof drow.PERIOD === 'number' && Number.isFinite(drow.PERIOD)
            ? `Period: ${String(drow.PERIOD)}`
            : '',
          drow.NO_ADDED ? `Αρ.: ${nz(drow.NO_ADDED)}` : '',
        ].filter(Boolean);
        const obligationNotes = notesParts.join('\n').slice(0, 15900);

        insObligation.run({
          Id: docId,
          ClientId: partyId,
          Title: title.slice(0, 2048),
          Category: 'Έντυπο',
          DueDate: due,
          Status: st,
          Notes: obligationNotes.length ? obligationNotes : null,
          CreatedAt: sqlDatetimeFromAny(drow.DATE_CREATED),
        });
        obligationsDocuments++;

        const blob =
          drow.CUSTOM_FILE instanceof Buffer && (drow.CUSTOM_FILE as Buffer).length > 0
            ? (drow.CUSTOM_FILE as Buffer)
            : null;

        let extGuess = nz(drow.CUSTOM_FILENAME) ? path.extname(nz(drow.CUSTOM_FILENAME)) : '';
        if (!extGuess || extGuess.length > 14) extGuess = '.pdf';

        const fnameRaw = nz(drow.CUSTOM_FILENAME).trim();
        let displayName: string =
          sanitizeFileStem(fnameRaw ? path.basename(fnameRaw, path.extname(fnameRaw)) : '', '') ||
          sanitizeFileStem(`${typeDescr}-${String(docId)}`, `doc-${String(docId)}`);
        displayName = `${sanitizeFileStem(displayName, `doc-${String(docId)}`)}${
          fnameRaw && path.extname(fnameRaw) ? path.extname(fnameRaw) : extGuess
        }`;

        let destAbsWritten: string | null = null;

        if (blob) {
          const clientDir = path.join(opts.destDocsRoot, String(partyId));
          fs.mkdirSync(clientDir, { recursive: true });
          const destStem = sanitizeFileStem(
            path.basename(displayName, path.extname(displayName)),
            `doc-${String(docId)}`
          );
          const destExt =
            path.extname(displayName) && path.extname(displayName).length <= 14
              ? path.extname(displayName)
              : extGuess;
          destAbsWritten = path.resolve(clientDir, `${crypto.randomUUID()}-${destStem}${destExt}`);
          fs.writeFileSync(destAbsWritten, blob);
          documentBlobFilesWritten++;
        }

        if (blob && destAbsWritten) {
          insDocumentExplicitId.run({
            Id: docId,
            ClientId: partyId,
            FileName: path.basename(displayName),
            FilePath: destAbsWritten,
            UploadDate: sqlDatetimeFromAny(drow.DATE_CREATED),
            Description: nz(drow.COMMENTS) || `"${title}" (${String(y)}) από Tax`,
          });
          documentsInserted++;
        }
      }

      const calProgTotal = Math.max(1, calRows.length);
      emit({ phase: 'insert_calendar', current: 0, total: calProgTotal, dryRun: false });

      for (let i = 0; i < calRows.length; i++) {
        const shouldEmitProgress =
          calRows.length <= 1 ||
          i === 0 ||
          i === calRows.length - 1 ||
          (i + 1) % PROGRESS_INSERT_CAL_EVERY === 0;
        if (shouldEmitProgress) {
          emit({
            phase: 'insert_calendar',
            current: i + 1,
            total: calProgTotal,
            dryRun: false,
          });
        }

        const c = calRows[i]!;
        const partyRaw = c.Party_Id ?? c.PARTY_ID;
        const pid = typeof partyRaw === 'number' ? partyRaw : Number(partyRaw);
        if (!Number.isFinite(pid) || pid < 1) continue;

        const ex = dest!.prepare('SELECT 1 FROM Clients WHERE Id = ?').get(pid);
        if (!ex) continue;

        const apptIdRaw = c.AppointmentId ?? c.APPOINTMENTID;
        const apptId = typeof apptIdRaw === 'number' ? (apptIdRaw as number) : Number(apptIdRaw ?? i);
        const recurRaw = c.RecurrenceIndex ?? c.RECURRENCEINDEX ?? 0;
        const recur = typeof recurRaw === 'number' ? recurRaw : Number(recurRaw);
        const typeRaw = c.Type ?? c.TYPE ?? 0;
        const typeN = typeof typeRaw === 'number' ? typeRaw : Number(typeRaw);

        const synId =
          CALENDAR_OBLIGATION_ID_BASE +
          Math.abs(Number.isFinite(apptId) ? apptId : i) * 10_000 +
          Math.abs(Number.isFinite(recur) ? recur : 0) * 100 +
          Math.abs(Number.isFinite(typeN) ? typeN : 0);

        const subj =
          sanitizeFileStem(nz(c.Subject), 'Ραντεβού') || sanitizeFileStem(nz(c.Description), 'Ημερολόγιο');
        const body = nz(c.Description).slice(0, 15900);

        insObligation.run({
          Id: synId,
          ClientId: pid,
          Title: subj.slice(0, 2048),
          Category: 'Ημερολόγιο',
          DueDate: yyyyMmDdFromAny(c.StartTime, new Date().toISOString().slice(0, 10)),
          Status: 'pending',
          Notes: body.length ? body : null,
          CreatedAt: sqlDatetimeFromAny(c.StartTime ?? c.EndTime),
        });
        obligationsCalendar++;
      }
    })();
    dest.pragma('foreign_keys = ON');

    emit({ phase: 'finalize', current: 1, total: 1, dryRun: false });
    emit({ phase: 'done', current: 1, total: 1, dryRun: false });

    return {
      ok: true,
      dryRun: false,
      parties: partyRows.length,
      documentsInserted,
      documentBlobFilesWritten,
      obligationsDocuments,
      obligationsCalendar,
      parseWarnings: 0,
      wiped: true,
    };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return {
      ok: false,
      dryRun: dry,
      parties: partyRows.length,
      documentsInserted,
      documentBlobFilesWritten,
      obligationsDocuments,
      obligationsCalendar,
      parseWarnings: 0,
      wiped: false,
      error: msg,
    };
  } finally {
    try {
      dest?.close();
    } catch {
      /* */
    }
  }
}
