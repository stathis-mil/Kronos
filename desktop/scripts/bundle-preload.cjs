/**
 * Ο ενδοδιερμηνειακός preload πάνω στο `sandbox: true` συχνά δεν ρυθμίζει σωστά extra `require`
 * για `./shared/ipc`· bundle-αρουμε το preload ώστε να μπαίνει ένα κοινωνικό αρχείο (και τα channel names μέσα).
 */

const path = require('path');
const esbuild = require('esbuild');

const rootDir = path.join(__dirname, '..');

esbuild
  .build({
    absWorkingDir: rootDir,
    entryPoints: ['electron/preload.ts'],
    outfile: path.join(rootDir, 'dist-electron', 'electron', 'preload.js'),
    bundle: true,
    platform: 'node',
    format: 'cjs',
    target: ['node20'],
    /** Το πρόμοθρεπτο τρώγεται από τον Electron ως ρητή εξάρτηση· δεν είναι npm package. */
    external: ['electron'],
    sourcemap: false,
    logLevel: 'warning',
  })
  .catch((err) => {
    console.error('[bundle-preload]', err instanceof Error ? err.stack : String(err));
    process.exit(1);
  });
