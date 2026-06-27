import fs from 'fs';
import path from 'path';
import type { BrowserWindow } from 'electron';
import type { SaveDialogOptions } from 'electron';
import { dialog } from 'electron';
import archiver from 'archiver';
import type { ClientEntity, ClientExportResult } from '../shared/ipc';
import { clientsGet } from './db/clients';
import { openDatabase } from './db/database';
import { isPathUnderManagedRoot } from './db/documents';

function safeFileBase(name: string): string {
  return (
    name
      .replace(/[<>:"/\\|?*\x00-\x1f]/g, '_')
      .trim()
      .slice(0, 120) || 'file'
  );
}

export type GatherClientSnapshotResult =
  | {
      ok: true;
      client: ClientEntity;
      obligations: Record<string, unknown>[];
      documents: Record<string, unknown>[];
    }
  | { ok: false; error: 'invalid' | 'client_not_found' };

/** Κοινή ανάγνωση DB για JSON και ZIP εξαγωγή. */
export function gatherClientSnapshotData(clientId: number): GatherClientSnapshotResult {
  if (!Number.isFinite(clientId) || clientId < 1) {
    return { ok: false, error: 'invalid' };
  }
  const c = clientsGet(clientId);
  if (!c.ok || !c.client) {
    return { ok: false, error: 'client_not_found' };
  }
  const db = openDatabase();
  const obligations = db
    .prepare(
      `SELECT Id, ClientId, Title, Category, DueDate, Status, Notes, CreatedAt FROM Obligations
       WHERE ClientId = ? ORDER BY date(DueDate) ASC`
    )
    .all(clientId) as Record<string, unknown>[];
  const documents = db
    .prepare(
      `SELECT Id, ClientId, FileName, FilePath, UploadDate, Description FROM Documents
       WHERE ClientId = ? ORDER BY datetime(UploadDate) DESC`
    )
    .all(clientId) as Record<string, unknown>[];
  return { ok: true, client: c.client, obligations, documents };
}

/**
 * Εξαγωγή μεταδεδομένων πελάτη σε JSON (υποχρεώσεις, έγγραφα όπως στον πίνακα).
 */
export async function exportClientSnapshotJson(
  parent: BrowserWindow | null,
  clientId: number
): Promise<ClientExportResult> {
  const gathered = gatherClientSnapshotData(clientId);
  if (!gathered.ok) {
    return { ok: false as const, error: gathered.error };
  }

  const snapshot = {
    format: 'kronos-client-snapshot',
    schemaVersion: 2,
    exportedAt: new Date().toISOString(),
    note: 'Μόνο μεταδεδομένα. Το FilePath ανά έγγραφο παραμένει διαδρομή στο τοπικό PC. schemaVersion 2: όπου υπάρχουν στη βάση, τα πεδία πυλών του client (κωδικοί σε απλό κείμενο) συμπεριλαμβάνονται· η εισαγωγή δέχεται ακόμη και snapshots v1 χωρίς αυτά.',
    client: gathered.client,
    obligations: gathered.obligations,
    documents: gathered.documents,
  };

  const defaultPath = `kronos-${safeFileBase(gathered.client.Name)}-${safeFileBase(gathered.client.AFM)}.json`;

  const opts: SaveDialogOptions = {
    title: 'Αποθήκευση εξαγωγής πελάτη',
    defaultPath,
    filters: [{ name: 'JSON', extensions: ['json'] }],
  };

  const { canceled, filePath } = parent
    ? await dialog.showSaveDialog(parent, opts)
    : await dialog.showSaveDialog(opts);

  if (canceled || !filePath) {
    return { ok: false as const, error: 'cancelled' as const };
  }

  try {
    fs.writeFileSync(filePath, `${JSON.stringify(snapshot, null, 2)}\n`, 'utf8');
  } catch {
    return { ok: false as const, error: 'write_failed' as const };
  }

  return { ok: true as const, savedPath: filePath };
}

/**
 * Εξαγωγή ZIP: snapshot.json + φάκελος files/ με αντιγραμμένα διαχειριζόμενα αρχέγγραφα όπου υπάρχουν στο δίσκο.
 */
export async function exportClientSnapshotZip(
  parent: BrowserWindow | null,
  clientId: number
): Promise<ClientExportResult> {
  const gathered = gatherClientSnapshotData(clientId);
  if (!gathered.ok) {
    return { ok: false as const, error: gathered.error };
  }

  const documentsForZip = gathered.documents.map((row) => {
    const id = Number(row.Id);
    const fp = String(row.FilePath ?? '');
    const fileName = String(row.FileName ?? '');
    const safeFn = safeFileBase(path.basename(fileName));
    const entry = `files/doc-${String(id)}-${safeFn}`;
    const exists = fp && fs.existsSync(fp);
    const managed = exists && isPathUnderManagedRoot(fp);
    return {
      Id: id,
      ClientId: Number(row.ClientId),
      FileName: fileName,
      UploadDate: row.UploadDate,
      Description: row.Description,
      zipEntry: managed ? entry : null,
      fileIncluded: Boolean(managed),
      skipReason: managed ? null : !exists ? 'file_missing' : 'not_managed_path',
    };
  });

  const snapshot = {
    format: 'kronos-client-snapshot-zip',
    schemaVersion: 2,
    exportedAt: new Date().toISOString(),
    note: 'Περιλαμβάνει snapshot.json και φάκελο files/. Κάθε έγγραφο με zipEntry δείχνει τη θέση του αρχείου μέσα στο ZIP. Ο client ακολουθεί schema v2 όπως στο standalone JSON snapshot (με πύλες όταν υπάρχουν).',
    client: gathered.client,
    obligations: gathered.obligations,
    documents: documentsForZip,
  };

  const defaultPath = `kronos-${safeFileBase(gathered.client.Name)}-${safeFileBase(gathered.client.AFM)}.zip`;

  const opts: SaveDialogOptions = {
    title: 'Αποθήκευση ZIP πελάτη (με αρχεία)',
    defaultPath,
    filters: [{ name: 'Αρχείο ZIP', extensions: ['zip'] }],
  };

  const { canceled, filePath } = parent
    ? await dialog.showSaveDialog(parent, opts)
    : await dialog.showSaveDialog(opts);

  if (canceled || !filePath) {
    return { ok: false as const, error: 'cancelled' as const };
  }

  const output = fs.createWriteStream(filePath);
  const archive = archiver('zip', { zlib: { level: 9 } });

  try {
    await new Promise<void>((resolve, reject) => {
      output.on('close', () => resolve());
      output.on('error', reject);
      archive.on('error', reject);
      archive.pipe(output);

      archive.append(`${JSON.stringify(snapshot, null, 2)}\n`, { name: 'snapshot.json' });

      for (const row of gathered.documents) {
        const id = Number(row.Id);
        const fp = String(row.FilePath ?? '');
        const fn = String(row.FileName ?? '');
        const safeFn = safeFileBase(path.basename(fn));
        const entry = `files/doc-${String(id)}-${safeFn}`;
        if (fp && fs.existsSync(fp) && isPathUnderManagedRoot(fp)) {
          archive.file(fp, { name: entry });
        }
      }

      void archive.finalize();
    });
  } catch {
    try {
      if (fs.existsSync(filePath)) fs.unlinkSync(filePath);
    } catch {
      /* αγνοούμε καθάρισμα */
    }
    return { ok: false as const, error: 'zip_failed' as const };
  }

  return { ok: true as const, savedPath: filePath };
}
