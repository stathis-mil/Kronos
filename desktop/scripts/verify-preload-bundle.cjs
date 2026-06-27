/** Προλαμβάνει regression: unpackaged preload που ξανά ρωτά `./shared/ipc` σπάει με `sandbox: true`. */

const fs = require('fs');
const path = require('path');

const p = path.join(__dirname, '..', 'dist-electron', 'electron', 'preload.js');

if (!fs.existsSync(p)) {
  console.error('[verify-preload-bundle] Δεν υπάρχει', p);
  process.exit(1);
}

const src = fs.readFileSync(p, 'utf8');
if (/require\s*\(\s*['"`][^'"`]*[/\\]+shared[/\\]+ipc/i.test(src)) {
  console.error(
    '[verify-preload-bundle] Το preload ακόμα κάνει require σε διαδρομή shared/ipc — τρέξτε bundle-preload μετά το tsc.'
  );
  process.exit(1);
}
if (!src.includes('exposeInMainWorld')) {
  console.error('[verify-preload-bundle] Λείπει exposeInMainWorld — κατεστραμένο preload bundle.');
  process.exit(1);
}
