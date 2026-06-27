/**
 * Preflight for local two-version update test (feed + installed app).
 *
 * Usage: node scripts/e2e-update-preflight.cjs [feedUrl]
 */
const fs = require('fs');
const http = require('http');
const path = require('path');
const { parseLatestYmlArtifact, parseLatestYmlVersion } = require('./lib/parse-latest-yml.cjs');

const feedUrl = (process.argv[2] || 'http://127.0.0.1:8765/').replace(/\/?$/, '/');
const latestUrl = new URL('latest.yml', feedUrl).href;

const installCandidates = [
  path.join(process.env.LOCALAPPDATA || '', 'Programs', 'Kronos', 'Kronos.exe'),
  path.join(process.env.LOCALAPPDATA || '', 'Programs', 'kronos-desktop', 'Kronos.exe'),
  path.join(process.env.ProgramFiles || '', 'Kronos', 'Kronos.exe'),
];

function fail(msg) {
  console.error(`[e2e:preflight] ${msg}`);
  process.exit(1);
}

function fetchText(url) {
  return new Promise((resolve, reject) => {
    http
      .get(url, (res) => {
        if (res.statusCode !== 200) {
          reject(new Error(`HTTP ${res.statusCode} for ${url}`));
          res.resume();
          return;
        }
        let body = '';
        res.setEncoding('utf8');
        res.on('data', (c) => {
          body += c;
        });
        res.on('end', () => resolve(body));
      })
      .on('error', reject);
  });
}

async function main() {
  const kronosExe = installCandidates.find((p) => fs.existsSync(p));
  if (!kronosExe) {
    fail('Installed Kronos.exe not found. Install dist/e2e-old/Kronos Setup 0.1.0.exe first.');
  }

  let latestText;
  try {
    latestText = await fetchText(latestUrl);
  } catch (e) {
    fail(`Feed not reachable at ${latestUrl}: ${e instanceof Error ? e.message : e}`);
  }

  const remoteVersion = parseLatestYmlVersion(latestText);
  if (!remoteVersion) fail('latest.yml has no version field');

  const artifact = parseLatestYmlArtifact(latestText);
  if (!artifact) fail('latest.yml has no path field');

  const installerDir = path.join(__dirname, '..', 'dist', 'installer');
  if (!fs.existsSync(path.join(installerDir, artifact))) {
    fail(`Feed artifact missing on disk: ${artifact}`);
  }

  console.log('[e2e:preflight] OK');
  console.log(`  Installed: ${kronosExe}`);
  console.log(`  Feed:      ${feedUrl}`);
  console.log(`  Remote:    ${remoteVersion} (${artifact})`);
  console.log('');
  console.log('Next: launch with KRONOS_UPDATE_BASE_URL, login, check/download/restart from UI.');
}

main().catch((e) => fail(e instanceof Error ? e.message : String(e)));
