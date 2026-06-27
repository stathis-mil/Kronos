import path from 'path';
import fs from 'fs';
import crypto from 'crypto';
import type { BrowserWindow } from 'electron';
import { dialog } from 'electron';
import type { OpenDialogOptions } from 'electron';
import type { DocumentImportResult } from '../shared/ipc';
import { documentsInsertDb, getManagedDocumentsRoot } from './db/documents';

function sanitizeBaseSegment(name: string): string {
  return (
    name
      .replace(/[<>:"/\\|?*\x00-\x1f]/g, '_')
      .trim()
      .slice(0, 160) || 'file'
  );
}

export async function documentsImportFromDialog(
  parent: BrowserWindow | null | undefined,
  clientId: number,
  description: string | undefined
): Promise<DocumentImportResult> {
  if (!Number.isFinite(clientId) || clientId < 1) {
    return { ok: false, error: 'invalid' };
  }

  const opts: OpenDialogOptions = {
    title: 'Επιλογή αρχείου για τον πελάτη',
    properties: ['openFile'],
    buttonLabel: 'Εισαγωγή',
    filters: [
      {
        name: 'Έγγραφα λογιστηρίου',
        extensions: [
          'pdf',
          'png',
          'jpg',
          'jpeg',
          'webp',
          'doc',
          'docx',
          'xls',
          'xlsx',
          'ppt',
          'pptx',
          'csv',
          'txt',
          'xml',
          'zip',
          '7z',
        ],
      },
      { name: 'Όλα τα αρχεία', extensions: ['*'] },
    ],
  };

  const { canceled, filePaths } = parent
    ? await dialog.showOpenDialog(parent, opts)
    : await dialog.showOpenDialog(opts);

  if (canceled || !filePaths?.[0]) {
    return { ok: false, error: 'cancelled' };
  }

  const srcAbs = path.resolve(filePaths[0]);

  try {
    const stat = fs.statSync(srcAbs);
    if (!stat.isFile()) {
      return { ok: false, error: 'not_a_file' };
    }
  } catch {
    return { ok: false, error: 'read_failed' };
  }

  const ext = path.extname(srcAbs);
  let baseDisplay = sanitizeBaseSegment(path.basename(srcAbs, ext)) + ext;
  if (!baseDisplay || baseDisplay === ext) baseDisplay = 'document' + (ext || '');

  const clientDir = path.join(getManagedDocumentsRoot(), String(clientId));
  fs.mkdirSync(clientDir, { recursive: true });

  const destFile = `${crypto.randomUUID()}${ext || ''}`;
  const destAbs = path.join(clientDir, destFile);

  try {
    fs.copyFileSync(srcAbs, destAbs);
  } catch {
    return { ok: false, error: 'copy_failed' };
  }

  const descTrim = description?.trim();
  const ins = documentsInsertDb(clientId, baseDisplay.slice(0, 255), destAbs, descTrim ? descTrim : null);
  if (!ins.ok) {
    try {
      fs.unlinkSync(destAbs);
    } catch {
      /* best effort καθάρισμα αν απέτυχε η εγγραφή στη DB */
    }
    return { ok: false, error: ins.error };
  }

  return { ok: true, id: ins.id };
}
