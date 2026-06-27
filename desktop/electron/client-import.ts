import path from 'path';
import fs from 'fs';
import os from 'os';
import crypto from 'crypto';
import type { BrowserWindow, OpenDialogOptions } from 'electron';
import { dialog } from 'electron';
import AdmZip from 'adm-zip';
import type { ClientImportResult, ClientSavePayload, ObligationSavePayload } from '../shared/ipc';
import { openDatabase } from './db/database';
import { clientsInsertWithDb } from './db/clients';
import { obligationsInsertWithDb } from './db/obligations';
import { documentsInsertDb, getManagedDocumentsRoot } from './db/documents';

function nz(s: unknown): string {
  const t = s == null ? '' : String(s).trim();
  return t;
}

function nzNull(s: unknown): string | null {
  const t = nz(s);
  return t === '' ? null : t;
}

function clientRowToPayload(c: Record<string, unknown>): ClientSavePayload | null {
  const Name = nz(c.Name);
  const AFM = nz(c.AFM);
  if (!Name || !AFM) return null;
  return {
    Name,
    AFM,
    Email: nzNull(c.Email) ?? '',
    Phone: nzNull(c.Phone) ?? '',
    Phone2: nzNull(c.Phone2) ?? '',
    Cellphone: nzNull(c.Cellphone) ?? '',
    JobAddress: nzNull(c.JobAddress) ?? '',
    JobCity: nzNull(c.JobCity) ?? '',
    JobPostcode: nzNull(c.JobPostcode) ?? '',
    HomeAddress: nzNull(c.HomeAddress) ?? '',
    HomeCity: nzNull(c.HomeCity) ?? '',
    HomePostcode: nzNull(c.HomePostcode) ?? '',
    Address: nzNull(c.Address) ?? '',
    DOY: nzNull(c.DOY) ?? '',
    Job: nzNull(c.Job) ?? '',
    AMKA: nzNull(c.AMKA) ?? '',
    IBAN: nzNull(c.IBAN) ?? '',
    Bank: nzNull(c.Bank) ?? '',
    Notes: nzNull(c.Notes) ?? '',
    TaxisUsername: nzNull(c.TaxisUsername) ?? '',
    TaxisPassword: nzNull(c.TaxisPassword) ?? '',
    IntrastatUsername: nzNull(c.IntrastatUsername) ?? '',
    IntrastatPassword: nzNull(c.IntrastatPassword) ?? '',
    EstateUsername: nzNull(c.EstateUsername) ?? '',
    EstatePassword: nzNull(c.EstatePassword) ?? '',
    OAEEUsername: nzNull(c.OAEEUsername) ?? '',
    OAEEPassword: nzNull(c.OAEEPassword) ?? '',
    OAEDUsername: nzNull(c.OAEDUsername) ?? '',
    OAEDPassword: nzNull(c.OAEDPassword) ?? '',
    GEMHUsername: nzNull(c.GEMHUsername) ?? '',
    GEMHPassword: nzNull(c.GEMHPassword) ?? '',
    CloudUsername: nzNull(c.CloudUsername) ?? '',
    KEAOUsername: nzNull(c.KEAOUsername) ?? '',
    KEAOPassword: nzNull(c.KEAOPassword) ?? '',
  };
}

function dueNorm(raw: unknown): string {
  const s = nz(raw);
  if (s.length >= 10 && /^\d{4}-\d{2}-\d{2}/.test(s)) return s.slice(0, 10);
  return s;
}

function obligationRowToSave(row: Record<string, unknown>): ObligationSavePayload | null {
  const Title = nz(row.Title);
  const DueDate = dueNorm(row.DueDate);
  if (!Title || !DueDate) return null;
  return {
    Title,
    Category: nz(row.Category) || 'Άλλο',
    DueDate,
    Status: nz(row.Status) || 'pending',
    Notes: nzNull(row.Notes) ?? '',
  };
}

/** Ασφαλές path κάτω από extract root (path traversal μέσω zip). */
export function resolvedPathUnderRoot(rootDir: string, relativeEntry: string): string | null {
  const trimmed = relativeEntry.replace(/\\/g, '/').replace(/^\/+/, '').trim();
  if (!trimmed || trimmed.includes('..')) return null;
  const base = path.resolve(rootDir);
  const full = path.resolve(path.join(base, trimmed));
  const relToBase = path.relative(base, full);
  if (!relToBase || relToBase.startsWith('..') || path.isAbsolute(relToBase)) return null;
  return full;
}

type ParsedSnapshot =
  | { kind: 'json'; snapshot: Record<string, unknown> }
  | { kind: 'zip'; snapshot: Record<string, unknown>; extractRoot: string };

function parseImportedFile(
  absPath: string
): ParsedSnapshot | { error: NonNullable<ClientImportResult['error']> } {
  const lower = absPath.toLowerCase();

  if (lower.endsWith('.zip')) {
    let zip: AdmZip;
    try {
      zip = new AdmZip(absPath);
    } catch {
      return { error: 'read_failed' };
    }

    const entry = zip.getEntry('snapshot.json');
    if (!entry) return { error: 'parse_failed' };
    let raw: string;
    try {
      raw = entry.getData().toString('utf8');
    } catch {
      return { error: 'parse_failed' };
    }
    let snapshot: Record<string, unknown>;
    try {
      snapshot = JSON.parse(raw) as Record<string, unknown>;
    } catch {
      return { error: 'parse_failed' };
    }

    const tmpRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'kronos-import-'));
    try {
      zip.extractAllTo(tmpRoot, true);
    } catch {
      fs.rmSync(tmpRoot, { recursive: true, force: true });
      return { error: 'read_failed' };
    }

    const snapFs = path.join(tmpRoot, 'snapshot.json');
    if (!fs.existsSync(snapFs)) {
      fs.rmSync(tmpRoot, { recursive: true, force: true });
      return { error: 'parse_failed' };
    }

    return { kind: 'zip', snapshot, extractRoot: tmpRoot };
  }

  if (lower.endsWith('.json')) {
    try {
      const raw = fs.readFileSync(absPath, 'utf8');
      const snapshot = JSON.parse(raw) as Record<string, unknown>;
      return { kind: 'json', snapshot };
    } catch {
      return { error: 'parse_failed' };
    }
  }

  return { error: 'unsupported_file' };
}

function validateSnapshot(s: Record<string, unknown>): boolean {
  const fmt = nz(s.format);
  const sv = Number(s.schemaVersion);
  if (!(fmt === 'kronos-client-snapshot' || fmt === 'kronos-client-snapshot-zip')) return false;
  if (!Number.isFinite(sv) || sv < 1 || sv > 10) return false;
  const c = s.client;
  if (!c || typeof c !== 'object') return false;
  return Boolean(nz((c as Record<string, unknown>).Name) && nz((c as Record<string, unknown>).AFM));
}

export async function importClientSnapshotInteractive(
  parent: BrowserWindow | null
): Promise<ClientImportResult> {
  const opts: OpenDialogOptions = {
    title: 'Εισαγωγή snapshot πελάτη (JSON ή ZIP Kronos)',
    properties: ['openFile'],
    filters: [
      { name: 'Kronos snapshots', extensions: ['json', 'zip'] },
      { name: 'Όλα', extensions: ['*'] },
    ],
  };

  const { canceled, filePaths } = parent
    ? await dialog.showOpenDialog(parent, opts)
    : await dialog.showOpenDialog(opts);

  if (canceled || !filePaths?.[0]) return { ok: false, error: 'cancelled' };

  const picked = path.resolve(filePaths[0]);
  let extractRootCleanup: string | null = null;

  try {
    const parsed = parseImportedFile(picked);
    if ('error' in parsed) return { ok: false, error: parsed.error };

    if (parsed.kind === 'zip') {
      extractRootCleanup = parsed.extractRoot;
    }

    const snap = parsed.snapshot;
    if (!validateSnapshot(snap)) {
      return { ok: false, error: 'invalid_snapshot' };
    }

    const isZipFormat = nz(snap.format) === 'kronos-client-snapshot-zip';
    const payload = clientRowToPayload(snap.client as Record<string, unknown>);
    if (!payload) return { ok: false, error: 'invalid_snapshot' };

    let fatal: ClientImportResult['error'] | null = null;
    let newClientId = 0;
    const db = openDatabase();

    try {
      db.transaction(() => {
        const cins = clientsInsertWithDb(db, payload);
        if (!cins.ok) {
          fatal = cins.error === 'duplicate_afm' ? 'duplicate_afm' : 'invalid_snapshot';
          throw new Error('rollback');
        }
        newClientId = cins.id!;
        const obList = Array.isArray(snap.obligations) ? snap.obligations : [];
        for (const raw of obList) {
          if (!raw || typeof raw !== 'object') continue;
          const obPayload = obligationRowToSave(raw as Record<string, unknown>);
          if (!obPayload) {
            fatal = 'invalid_obligation_tx';
            throw new Error('rollback');
          }
          const ins = obligationsInsertWithDb(db, newClientId, obPayload);
          if (!ins.ok) {
            fatal = 'invalid_obligation_tx';
            throw new Error('rollback');
          }
        }
      })();
    } catch {
      if (fatal === 'duplicate_afm') return { ok: false, error: 'duplicate_afm' };
      if (fatal) return { ok: false, error: fatal };
      return { ok: false, error: 'invalid_snapshot' };
    }

    let documentsImported = 0;
    let documentsSkipped = 0;
    const docs = Array.isArray(snap.documents) ? snap.documents : [];
    const clientDir = path.join(getManagedDocumentsRoot(), String(newClientId));
    fs.mkdirSync(clientDir, { recursive: true });

    for (const d of docs) {
      if (!d || typeof d !== 'object') {
        documentsSkipped++;
        continue;
      }
      const row = d as Record<string, unknown>;
      const fileName = nz(row.FileName);
      const descRaw = nzNull(row.Description);
      let sourceAbs: string | null = null;
      const zipRel = nz(row.zipEntry);

      if (isZipFormat && zipRel && parsed.kind === 'zip') {
        const safe = resolvedPathUnderRoot(parsed.extractRoot, zipRel.replace(/\\/g, '/'));
        if (safe && fs.existsSync(safe) && fs.statSync(safe).isFile()) sourceAbs = safe;
      }

      if (!fileName || !sourceAbs) {
        documentsSkipped++;
        continue;
      }

      try {
        const ext = path.extname(fileName);
        const destName = crypto.randomUUID() + (ext || '');
        const destAbs = path.join(clientDir, destName);
        fs.copyFileSync(sourceAbs, destAbs);
        const ins = documentsInsertDb(newClientId, fileName, destAbs, descRaw);
        if (ins.ok) documentsImported++;
        else documentsSkipped++;
      } catch {
        documentsSkipped++;
      }
    }

    const obligationsCount = Array.isArray(snap.obligations)
      ? snap.obligations.filter((x) => x && typeof x === 'object').length
      : 0;

    return {
      ok: true,
      clientId: newClientId,
      obligationsImported: obligationsCount,
      documentsImported,
      documentsSkipped,
    };
  } finally {
    if (extractRootCleanup) {
      try {
        fs.rmSync(extractRootCleanup, { recursive: true, force: true });
      } catch {
        /* */
      }
    }
  }
}
