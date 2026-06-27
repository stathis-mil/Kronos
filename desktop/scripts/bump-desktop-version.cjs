/**
 * Αύξηση έκδοσης στο desktop/package.json (semver patch/minor/major ή ρητή X.Y.Z).
 *
 * Χρήση:
 *   npm run bump:version -- patch
 *   npm run bump:version -- minor
 *   npm run bump:version -- 0.2.0
 */
const fs = require('fs');
const path = require('path');

const desktopRoot = path.join(__dirname, '..');
const pkgPath = path.join(desktopRoot, 'package.json');
const pkg = JSON.parse(fs.readFileSync(pkgPath, 'utf8'));

const arg = (process.argv[2] || 'patch').trim();

function parseSemver(v) {
  const m = /^(\d+)\.(\d+)\.(\d+)$/.exec(v);
  if (!m) return null;
  return { major: +m[1], minor: +m[2], patch: +m[3] };
}

let next = parseSemver(pkg.version);
if (!next) {
  console.error(`[bump:version] Μη έγκυρη τρέχουσα έκδοση: ${pkg.version}`);
  process.exit(1);
}

if (/^\d+\.\d+\.\d+$/.test(arg)) {
  next = parseSemver(arg);
  if (!next) {
    console.error(`[bump:version] Μη έγκυρο semver: ${arg}`);
    process.exit(1);
  }
} else if (arg === 'major') {
  next = { major: next.major + 1, minor: 0, patch: 0 };
} else if (arg === 'minor') {
  next = { major: next.major, minor: next.minor + 1, patch: 0 };
} else if (arg === 'patch') {
  next = { major: next.major, minor: next.minor, patch: next.patch + 1 };
} else {
  console.error('[bump:version] Χρήση: patch | minor | major | X.Y.Z');
  process.exit(1);
}

const nextStr = `${next.major}.${next.minor}.${next.patch}`;
pkg.version = nextStr;
fs.writeFileSync(pkgPath, `${JSON.stringify(pkg, null, 2)}\n`, 'utf8');

console.log(`[bump:version] ${pkg.name} → ${nextStr}`);
console.log('[bump:version] Επόμενα: ενημερώστε build/release-notes.md, npm run release:preflight, npm run dist:updates');
