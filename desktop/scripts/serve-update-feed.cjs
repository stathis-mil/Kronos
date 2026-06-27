/**
 * Απλός static HTTP server για generic feed του electron-updater (latest.yml + installer).
 *
 * Χρήση:
 *   npm run updates:serve
 *   npm run updates:serve -- 9000
 *   npm run updates:serve -- 8765 "C:\path\to\dist\installer"
 */
const http = require('http');
const fs = require('fs');
const path = require('path');

const DEFAULT_PORT = 8765;
const DEFAULT_ROOT = path.join(__dirname, '..', 'dist', 'installer');

const port = Number(process.argv[2] || process.env.KRONOS_UPDATE_SERVE_PORT || DEFAULT_PORT);
const root = path.resolve(process.argv[3] || process.env.KRONOS_UPDATE_SERVE_DIR || DEFAULT_ROOT);

const MIME = {
  '.yml': 'text/yaml; charset=utf-8',
  '.yaml': 'text/yaml; charset=utf-8',
  '.exe': 'application/octet-stream',
  '.blockmap': 'application/octet-stream',
};

function safeFilePath(urlPath) {
  const rel = decodeURIComponent(urlPath).replace(/^\/+/, '').replace(/\.\./g, '');
  const filePath = path.normalize(path.join(root, rel));
  if (!filePath.startsWith(root)) return null;
  return filePath;
}

if (!fs.existsSync(root)) {
  console.error(`Ο φάκελος feed δεν υπάρχει: ${root}`);
  console.error('Τρέξτε πρώτα npm run dist:updates (ή dist:updates -- 0.1.1).');
  process.exit(1);
}

const server = http.createServer((req, res) => {
  const filePath = safeFilePath(new URL(req.url || '/', 'http://127.0.0.1').pathname);
  if (!filePath) {
    res.writeHead(403, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('Forbidden');
    return;
  }

  fs.stat(filePath, (statErr, stat) => {
    if (statErr || !stat.isFile()) {
      res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('Not found');
      return;
    }

    const ext = path.extname(filePath).toLowerCase();
    res.writeHead(200, {
      'Content-Type': MIME[ext] || 'application/octet-stream',
      'Cache-Control': 'no-store',
    });
    fs.createReadStream(filePath).pipe(res);
  });
});

server.listen(port, '127.0.0.1', () => {
  const base = `http://127.0.0.1:${port}/`;
  console.log(`Update feed: ${base}`);
  console.log(`Serving:   ${root}`);
  console.log('');
  console.log('Για override runtime (προαιρετικά):');
  console.log(`  set KRONOS_UPDATE_BASE_URL=${base}`);
  console.log('');
  console.log('Σταματήστε με Ctrl+C.');
});
