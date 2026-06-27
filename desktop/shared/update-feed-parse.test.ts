import { createRequire } from 'node:module';
import { describe, expect, it } from 'vitest';

const require = createRequire(import.meta.url);
const { parseLatestYmlArtifact, parseLatestYmlVersion } = require('../scripts/lib/parse-latest-yml.cjs') as {
  parseLatestYmlArtifact: (text: string) => string | null;
  parseLatestYmlVersion: (text: string) => string | null;
};

const SAMPLE = `version: 0.1.1
files:
  - url: Kronos Setup 0.1.1.exe
    sha512: abc
path: Kronos Setup 0.1.1.exe
sha512: abc
releaseNotes: "- Desktop line"
`;

describe('parseLatestYml', () => {
  it('reads semver version', () => {
    expect(parseLatestYmlVersion(SAMPLE)).toBe('0.1.1');
  });

  it('reads artifact path with spaces (not first bullet in releaseNotes)', () => {
    expect(parseLatestYmlArtifact(SAMPLE)).toBe('Kronos Setup 0.1.1.exe');
  });

  it('prefers path over files url when both exist', () => {
    const text = `version: 1.0.0
files:
  - url: wrong.exe
path: Kronos Setup 1.0.0.exe`;
    expect(parseLatestYmlArtifact(text)).toBe('Kronos Setup 1.0.0.exe');
  });
});
