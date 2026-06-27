/**
 * One-shot εισαγωγή WPF `%LOCALAPPDATA%\\Kronos\\Data\\taxsystem.db` στην τοπική βάση Electron (`userData`/data/kronos.db).
 * Τρέχει με τον runtime του Electron για συμβατό ABI του better-sqlite3.
 *
 * Χρήση (με κλειστή την εφαρμογή Kronos Desktop για να μην κρατά κλείδωμα το WAL):
 *
 * npm run compile:electron
 * npx electron dist-electron/electron/cli-import-wpf.js --dry-run
 * npx electron dist-electron/electron/cli-import-wpf.js --force-wipe
 */
import { app } from 'electron';
import fs from 'fs';
import path from 'path';
import { mergeWpfSqliteIntoKronosDesktop } from './wpf-db-merge';

app.setName('Kronos');

function optValue(argv: string[], flag: string): string | undefined {
  const i = argv.indexOf(flag);
  if (i === -1) return undefined;
  return argv[i + 1];
}

function defaultLegacyPaths(): {
  legacyDbPath: string;
  legacyDocsRoot: string;
} {
  const la = process.env.LOCALAPPDATA;
  const kronosDb = path.join(la ?? '', 'Kronos', 'Data', 'taxsystem.db');
  const legacyDocs = path.join(la ?? '', 'Kronos', 'Documents');
  if (fs.existsSync(kronosDb)) return { legacyDbPath: kronosDb, legacyDocsRoot: legacyDocs };

  const tcDb = path.join(la ?? '', 'TaxSystemClone', 'Data', 'taxsystem.db');
  const tcDocs = path.join(la ?? '', 'TaxSystemClone', 'Documents');
  return { legacyDbPath: tcDb, legacyDocsRoot: tcDocs };
}

void app.whenReady().then(async () => {
  if (process.platform !== 'win32') {
    console.error('[kronos-import] Αυτός ο βοηθός προορίζεται για Windows με παλέτα %LOCALAPPDATA% Κronos.');
    process.exitCode = 1;
    await app.quit();
    return;
  }

  const argv = process.argv.slice(2);
  const dryRun = argv.includes('--dry-run');
  const forceWipe = argv.includes('--force-wipe');
  const defL = defaultLegacyPaths();
  const legacyDbPath = optValue(argv, '--legacy-db') ?? defL.legacyDbPath;

  /** Δίπλα στο `taxsystem.db`/`Data` ανεβαίνει ένα επίπεδο και διαβάζουμε τα Documents του ίδιου προφίλ εφαρμογής (Kronos ή TaxSystemClone). */
  const legacyDocsGuess = path.join(path.dirname(path.dirname(legacyDbPath)), 'Documents');

  const legacyDocsRoot =
    optValue(argv, '--legacy-docs') ??
    (fs.existsSync(legacyDocsGuess) ? legacyDocsGuess : defL.legacyDocsRoot);

  const ud = app.getPath('userData');
  const destDbPath = optValue(argv, '--dest-db') ?? path.join(ud, 'data', 'kronos.db');

  const destDocsRoot = optValue(argv, '--dest-docs') ?? path.join(ud, 'documents');

  console.log('[kronos-import] Electron userData (προεπιλογές προορισμού):', ud);

  console.log('[kronos-import] legacy DB:', legacyDbPath);
  console.log('[kronos-import] legacy docs:', legacyDocsRoot);
  console.log('[kronos-import] destination DB:', destDbPath);

  const res = mergeWpfSqliteIntoKronosDesktop({
    legacyDbPath,
    legacyDocsRoot,
    destDbPath,
    destDocsRoot,
    dryRun,
    forceWipe,
  });

  console.log(JSON.stringify(res, null, 2));

  process.exitCode = res.ok ? 0 : 1;
  await app.quit();
});
