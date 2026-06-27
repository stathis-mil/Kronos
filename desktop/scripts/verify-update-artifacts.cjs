/**
 * Επαλήθευση ότι το dist:updates / CI NSIS παρήγαγε έγκυρο generic feed.
 *
 * Χρήση: node scripts/verify-update-artifacts.cjs [installerDir]
 */
const fs = require('fs');
const path = require('path');
const { parseLatestYmlArtifact, parseLatestYmlVersion } = require('./lib/parse-latest-yml.cjs');

const dir = path.resolve(process.argv[2] || path.join(__dirname, '..', 'dist', 'installer'));

function fail(msg) {
  console.error(`[verify:update-artifacts] ${msg}`);
  process.exit(1);
}

if (!fs.existsSync(dir)) {
  fail(`Ο φάκελος δεν υπάρχει: ${dir}`);
}

const latestPath = path.join(dir, 'latest.yml');
if (!fs.existsSync(latestPath)) {
  fail(`Λείπει το latest.yml στο ${dir}`);
}

const latestText = fs.readFileSync(latestPath, 'utf8');
const semver = parseLatestYmlVersion(latestText);
if (!semver) {
  fail('Το latest.yml δεν περιέχει έγκυρο πεδίο version:');
}

if (!/^\d+\.\d+\.\d+(-[\w.+-]+)?$/.test(semver)) {
  fail(`Μη έγκυρο semver στο latest.yml: ${semver}`);
}

const artifactName = parseLatestYmlArtifact(latestText);
if (!artifactName) {
  fail('Το latest.yml δεν περιέχει url/path προς installer');
}
const artifactPath = path.join(dir, artifactName);
if (!fs.existsSync(artifactPath)) {
  fail(`Το αρχείο που αναφέρει το latest.yml δεν βρέθηκε: ${artifactName}`);
}

const exes = fs
  .readdirSync(dir)
  .filter((f) => f.toLowerCase().endsWith('.exe') && !f.toLowerCase().includes('uninstaller'));
if (exes.length === 0) {
  fail('Δεν βρέθηκε NSIS .exe στον φάκελο installer');
}

console.log(`[verify:update-artifacts] OK — version ${semver}, feed ${artifactName}`);
console.log(`[verify:update-artifacts] Dir: ${dir}`);
