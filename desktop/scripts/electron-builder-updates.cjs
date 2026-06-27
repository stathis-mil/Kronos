/**
 * NSIS build με generic publish metadata (latest.yml + app-update.yml) για τοπική δοκιμή updater.
 *
 * Χρήση:
 *   npm run dist:updates
 *   npm run dist:updates -- 0.1.1
 *
 * Προαιρετικά: KRONOS_UPDATE_FEED_URL=http://127.0.0.1:8765/
 */
const { spawnSync } = require('child_process');
const path = require('path');

const feedUrlRaw = process.env.KRONOS_UPDATE_FEED_URL || 'http://127.0.0.1:8765/';
const feedUrl = feedUrlRaw.endsWith('/') ? feedUrlRaw : `${feedUrlRaw}/`;
const extraVersion = process.argv[2]?.trim();

const preflightArgs = extraVersion ? [extraVersion] : [];
const preflight = spawnSync(
  'node',
  [path.join(__dirname, 'release-preflight.cjs'), ...preflightArgs],
  { stdio: 'inherit', cwd: path.join(__dirname, '..') }
);

if (preflight.status !== 0) {
  process.exit(preflight.status ?? 1);
}

const args = [
  '--win',
  'nsis',
  '--publish',
  'never',
  '-c.publish.provider=generic',
  `-c.publish.url=${feedUrl}`,
];

if (extraVersion) {
  args.push(`-c.extraMetadata.version=${extraVersion}`);
}

console.log(`[dist:updates] generic feed URL: ${feedUrl}`);
if (extraVersion) {
  console.log(`[dist:updates] extraMetadata.version: ${extraVersion}`);
}

const build = spawnSync('npm', ['run', 'build'], {
  stdio: 'inherit',
  shell: true,
  cwd: path.join(__dirname, '..'),
});

if (build.status !== 0) {
  process.exit(build.status ?? 1);
}

const pack = spawnSync('npx', ['electron-builder', ...args], {
  stdio: 'inherit',
  shell: true,
  cwd: path.join(__dirname, '..'),
});

if (pack.status !== 0) {
  process.exit(pack.status ?? 1);
}

const verifyArtifacts = spawnSync('node', [path.join(__dirname, 'verify-update-artifacts.cjs')], {
  stdio: 'inherit',
  cwd: path.join(__dirname, '..'),
});

if (verifyArtifacts.status !== 0) {
  process.exit(verifyArtifacts.status ?? 1);
}

const verifyPackaged = spawnSync('node', [path.join(__dirname, 'verify-packaged-app.cjs')], {
  stdio: 'inherit',
  cwd: path.join(__dirname, '..'),
});

process.exit(verifyPackaged.status ?? 1);
