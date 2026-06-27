/**
 * Parse electron-builder generic feed metadata (latest.yml).
 * Filenames may contain spaces (e.g. "Kronos Setup 0.1.1.exe") — do not use \\S+.
 */
function parseLatestYmlVersion(latestText) {
  const m = /^version:\s*(\S+)/m.exec(latestText);
  return m ? m[1] : null;
}

function parseLatestYmlArtifact(latestText) {
  const pathMatch = latestText.match(/^path:\s*(.+)$/m);
  const urlMatch = latestText.match(/^\s*-\s*url:\s*(.+)$/m);
  const name = (pathMatch?.[1] ?? urlMatch?.[1] ?? '').trim();
  return name || null;
}

module.exports = { parseLatestYmlVersion, parseLatestYmlArtifact };
