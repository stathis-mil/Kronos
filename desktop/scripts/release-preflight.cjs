/**
 * Έλεγχοι πριν από tag electron-v* ή dist:updates / dist.
 * Χρήση: npm run release:preflight [-- X.Y.Z]
 */
const fs = require('fs');
const path = require('path');

const desktopRoot = path.join(__dirname, '..');
const pkg = JSON.parse(fs.readFileSync(path.join(desktopRoot, 'package.json'), 'utf8'));
const targetVersion = process.argv[2]?.trim();

function warn(msg) {
  console.warn(`[release:preflight] ⚠ ${msg}`);
}

function ok(msg) {
  console.log(`[release:preflight] ✓ ${msg}`);
}

function fail(msg) {
  console.error(`[release:preflight] ✗ ${msg}`);
  process.exit(1);
}

const iconPath = path.join(desktopRoot, 'build', 'icon.png');
if (!fs.existsSync(iconPath)) {
  fail(`Λείπει το ${iconPath}`);
}
const iconSize = fs.statSync(iconPath).size;
if (iconSize < 1024) {
  fail(`Το icon.png είναι πολύ μικρό (${iconSize} bytes)`);
}
ok(`icon.png (${Math.round(iconSize / 1024)} KB)`);

const notesPath = path.join(desktopRoot, 'build', 'release-notes.md');
if (!fs.existsSync(notesPath)) {
  fail(`Λείπει το ${notesPath}`);
}
const notesText = fs.readFileSync(notesPath, 'utf8').trim();
if (notesText.length < 40) {
  warn('Το release-notes.md είναι σχεδόν κενό — συμπληρώστε το πριν από Release.');
} else if (/Τρέχουσα έκδοση/.test(notesText) && !/βελτιώσεις|fix|feature|διόρθω|νέο/i.test(notesText)) {
  warn('Το release-notes.md φαίνεται template — προσθέστε συγκεκριμένες αλλαγές.');
} else {
  ok('release-notes.md');
}

const semver = targetVersion || pkg.version;
if (!/^\d+\.\d+\.\d+(-[\w.+-]+)?$/.test(semver)) {
  fail(`Μη έγκυρο semver: ${semver}`);
}
ok(`έκδοση προς build: ${semver}`);

if (targetVersion && targetVersion !== pkg.version) {
  console.log(
    `[release:preflight] ℹ package.json=${pkg.version} · build/tag=${targetVersion} (OK με extraMetadata.version ή tag workflow)`
  );
}

const repoEnv = process.env.KRONOS_GITHUB_REPO?.trim();
if (repoEnv && /^[\w.-]+\/[\w.-]+$/.test(repoEnv)) {
  ok(`GitHub repo (env): ${repoEnv}`);
} else {
  warn('Για τοπικό dist:github: KRONOS_GITHUB_REPO=owner/repo · Στο CI χρησιμοποιείται το GitHub repository.');
}

try {
  const { execSync } = require('child_process');
  execSync('git rev-parse --is-inside-work-tree', { stdio: 'ignore', cwd: desktopRoot });
  ok('git repository');
  try {
    const remotes = execSync('git remote', { encoding: 'utf8', cwd: path.join(desktopRoot, '..') }).trim();
    if (remotes) ok(`git remotes: ${remotes.replace(/\n/g, ', ')}`);
    else warn('Δεν υπάρχει git remote — προσθέστε origin πριν το push tag.');
  } catch {
    warn('Δεν βρέθηκε git remote.');
  }
} catch {
  warn('Δεν είναι git repo — git init && git remote add origin … πριν από tag electron-v*');
}

console.log('');
console.log('Επόμενα βήματα:');
console.log(`  • Τοπικό feed:  npm run dist:updates -- ${semver}`);
console.log(`  • GitHub Release: git tag electron-v${semver} && git push origin electron-v${semver}`);
console.log('  • Ή workflow_dispatch → Desktop Electron NSIS (artifacts χωρίς Release)');
