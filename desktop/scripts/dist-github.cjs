/**
 * NSIS build με GitHub publish metadata (ίδιο με CI Desktop Electron NSIS, publish never τοπικά).
 *
 * Χρήση:
 *   set KRONOS_GITHUB_REPO=owner/repo
 *   npm run dist:github
 *   npm run dist:github -- 0.1.1
 */
const { spawnSync } = require('child_process');
const path = require('path');

const desktopRoot = path.join(__dirname, '..');
const repoRaw = process.env.KRONOS_GITHUB_REPO?.trim();
const extraVersion = process.argv[2]?.trim();

if (!repoRaw || !/^[\w.-]+\/[\w.-]+$/.test(repoRaw)) {
  console.error('[dist:github] Ορίστε KRONOS_GITHUB_REPO=owner/repo (π.χ. myorg/TaxSystem-Clone).');
  process.exit(1);
}

const [owner, repo] = repoRaw.split('/');

const preflightArgs = extraVersion ? [extraVersion] : [];
const preflight = spawnSync('node', [path.join(__dirname, 'release-preflight.cjs'), ...preflightArgs], {
  stdio: 'inherit',
  cwd: desktopRoot,
});
if (preflight.status !== 0) process.exit(preflight.status ?? 1);

const build = spawnSync('npm', ['run', 'build'], { stdio: 'inherit', shell: true, cwd: desktopRoot });
if (build.status !== 0) process.exit(build.status ?? 1);

const args = [
  '--win',
  'nsis',
  '--publish',
  'never',
  '-c.publish.provider=github',
  `-c.publish.owner=${owner}`,
  `-c.publish.repo=${repo}`,
];
if (extraVersion) args.push(`-c.extraMetadata.version=${extraVersion}`);

console.log(`[dist:github] metadata: github.com/${owner}/${repo} (publish never)`);
if (extraVersion) console.log(`[dist:github] extraMetadata.version: ${extraVersion}`);

const pack = spawnSync('npx', ['electron-builder', ...args], {
  stdio: 'inherit',
  shell: true,
  cwd: desktopRoot,
});
if (pack.status !== 0) process.exit(pack.status ?? 1);

for (const script of ['verify-update-artifacts.cjs', 'verify-packaged-app.cjs']) {
  const verify = spawnSync('node', [path.join(__dirname, script)], { stdio: 'inherit', cwd: desktopRoot });
  if (verify.status !== 0) process.exit(verify.status ?? 1);
}

console.log('[dist:github] OK — artifacts έτοιμα (local). Για Release: tag electron-v* στο GitHub.');
