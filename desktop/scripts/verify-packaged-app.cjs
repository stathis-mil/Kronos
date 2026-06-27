/**
 * Επαλήθευση win-unpacked μετά από electron-builder --dir ή NSIS unpack.
 * Χρήση: node scripts/verify-packaged-app.cjs [winUnpackedDir]
 */
const fs = require('fs');
const path = require('path');

const dir = path.resolve(
  process.argv[2] || path.join(__dirname, '..', 'dist', 'installer', 'win-unpacked')
);

function fail(msg) {
  console.error(`[verify:packaged-app] ${msg}`);
  process.exit(1);
}

if (!fs.existsSync(dir)) {
  fail(`Ο φάκελος δεν υπάρχει: ${dir} — τρέξτε npm run pack ή electron-builder --dir`);
}

const exe = path.join(dir, 'Kronos.exe');
if (!fs.existsSync(exe)) {
  fail('Λείπει το Kronos.exe στο win-unpacked');
}

const iconRes = path.join(dir, 'resources', 'icon.png');
if (!fs.existsSync(iconRes)) {
  fail('Λείπει το resources/icon.png — ελέγξτε extraResources στο electron-builder.yml');
}

const appUpdate = path.join(dir, 'resources', 'app-update.yml');
const hasUpdaterMeta = fs.existsSync(appUpdate);

console.log(`[verify:packaged-app] OK — ${dir}`);
console.log(`[verify:packaged-app] Kronos.exe + resources/icon.png`);
console.log(
  `[verify:packaged-app] app-update.yml: ${hasUpdaterMeta ? 'ναι (updater ενεργός με feed)' : 'όχι (αναμενόμενο για απλό npm run dist)'}`
);
