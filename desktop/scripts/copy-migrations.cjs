'use strict';

const fs = require('fs');
const path = require('path');

const src = path.join(__dirname, '..', 'electron', 'db', 'migrations');
const dest = path.join(__dirname, '..', 'dist-electron', 'electron', 'db', 'migrations');

fs.mkdirSync(dest, { recursive: true });

for (const f of fs.readdirSync(src)) {
  if (!f.endsWith('.sql')) continue;
  fs.copyFileSync(path.join(src, f), path.join(dest, f));
}

console.log('Copied SQL migrations →', dest);
