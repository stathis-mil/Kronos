/**
 * Εισαγωγή εξαγωγής φακέλου SQL του legacy Tax (dbo.*.Table.sql) στην τοπική βάση Electron (`userData`/data/kronos.db).
 * Τρέχει μέσω Electron λόγω του ABI του better-sqlite3.
 *
 * Κλείστε το Kronos Desktop πριν (κλείδωμα WAL / sqlite).
 *
 * ```powershell
 * cd desktop
 * npm run compile:electron
 * npx electron dist-electron/electron/cli-import-tax-folder.js --dry-run --progress --tax-folder "C:\\path\\to\\Tax"
 * npx electron dist-electron/electron/cli-import-tax-folder.js --confirm-wipe --tax-folder "C:\\path\\to\\Tax"
 * ```
 */
import { app } from 'electron';
import fs from 'fs';
import path from 'path';
import { mergeTaxExportSqlFolder } from './tax-folder-import';

app.setName('Kronos');

function optValue(argv: string[], flag: string): string | undefined {
  const i = argv.indexOf(flag);
  if (i === -1) return undefined;
  return argv[i + 1];
}

function requireTaxFolder(argv: string[]): string | null {
  const v = optValue(argv, '--tax-folder');
  if (v?.trim()) return path.resolve(v.trim());
  console.error('[kronos-tax-import] Λείπει --tax-folder <διαδρομή προς τον φάκελο των .sql (π.χ. …\\Tax)>.');
  return null;
}

void app.whenReady().then(async () => {
  const argv = process.argv.slice(2);
  const dryRun = argv.includes('--dry-run');
  const confirmWipe = argv.includes('--confirm-wipe');
  const progressLogs = argv.includes('--progress');

  const taxFolder = requireTaxFolder(argv);
  if (!taxFolder || !fs.existsSync(taxFolder)) {
    if (taxFolder) console.error('[kronos-tax-import] Ο φάκελος δεν υπάρχει:', taxFolder);
    process.exitCode = 1;
    await app.quit();
    return;
  }

  if (!dryRun && !confirmWipe) {
    console.error(
      '[kronos-tax-import] Μη destructively τρέξτε πρώτα --dry-run, ή για εγγραφή προσθέστε --confirm-wipe (διαγράφει όλους τους πελάτες/υποχρεώσεις/έγγραφα στην προορισμό DB).'
    );
    process.exitCode = 1;
    await app.quit();
    return;
  }

  const ud = app.getPath('userData');
  const defaultDb = path.join(ud, 'data', 'kronos.db');
  const defaultDocs = path.join(ud, 'documents');

  const destDbPath = optValue(argv, '--dest-db') ? path.resolve(optValue(argv, '--dest-db')!) : defaultDb;
  const destDocsRoot = optValue(argv, '--dest-docs')
    ? path.resolve(optValue(argv, '--dest-docs')!)
    : defaultDocs;

  console.log('[kronos-tax-import] Electron userData (προεπιλογές):', ud);
  console.log('[kronos-tax-import] tax folder:', taxFolder);
  console.log('[kronos-tax-import] destination DB:', destDbPath);
  console.log('[kronos-tax-import] documents root:', destDocsRoot);
  console.log('[kronos-tax-import] mode:', dryRun ? 'dry-run' : 'apply (με πλήρες wipe)');

  const res = mergeTaxExportSqlFolder({
    taxFolder,
    destDbPath,
    destDocsRoot,
    dryRun,
    onProgress: progressLogs
      ? (p) => {
          console.error(
            `[kronos-tax-import] ${String(p.phase)} ${String(p.current)}/${String(p.total)}${p.dryRun ? ' (dry)' : ''}`
          );
        }
      : undefined,
  });

  console.log(JSON.stringify(res, null, 2));

  process.exitCode = res.ok ? 0 : 1;
  await app.quit();
});
