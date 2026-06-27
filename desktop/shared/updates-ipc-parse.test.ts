import { describe, expect, it } from 'vitest';
import {
  parseUpdatesCheckResult,
  parseUpdatesDownloadResult,
  parseUpdatesGetStatusResult,
  parseUpdatesQuitInstallResult,
} from './updates-ipc-parse';

describe('parseUpdatesCheckResult', () => {
  it('δέχεται up_to_date', () => {
    expect(
      parseUpdatesCheckResult({
        ok: true,
        variant: 'up_to_date',
        currentVersion: '0.1.0',
        remoteVersion: '0.1.0',
      })
    ).toEqual({
      ok: true,
      variant: 'up_to_date',
      currentVersion: '0.1.0',
      remoteVersion: '0.1.0',
    });
  });

  it('δέχεται available με σημειώσεις', () => {
    expect(
      parseUpdatesCheckResult({
        ok: true,
        variant: 'available',
        currentVersion: '0.1.0',
        latestVersion: '0.1.1',
        releaseNotesSnippet: 'Fixes',
      })
    ).toEqual({
      ok: true,
      variant: 'available',
      currentVersion: '0.1.0',
      latestVersion: '0.1.1',
      releaseNotesSnippet: 'Fixes',
    });
  });

  it('δέχεται check_failed', () => {
    expect(
      parseUpdatesCheckResult({
        ok: false,
        reason: 'check_failed',
        message: 'network',
      })
    ).toEqual({ ok: false, reason: 'check_failed', message: 'network' });
  });

  it('απορρίπτει άγνωστο reason', () => {
    expect(parseUpdatesCheckResult({ ok: false, reason: 'bogus' })).toBeNull();
  });

  it('απορρίπτει μη-αντικείμενα', () => {
    expect(parseUpdatesCheckResult(null)).toBeNull();
    expect(parseUpdatesCheckResult('x')).toBeNull();
  });
});

describe('parseUpdatesDownloadResult', () => {
  it('δέχεται ok', () => {
    expect(parseUpdatesDownloadResult({ ok: true })).toEqual({ ok: true });
  });

  it('δέχεται no_update_info', () => {
    expect(
      parseUpdatesDownloadResult({ ok: false, reason: 'no_update_info', message: 'x' })
    ).toEqual({ ok: false, reason: 'no_update_info', message: 'x' });
  });
});

describe('parseUpdatesQuitInstallResult', () => {
  it('δέχεται ok και failed', () => {
    expect(parseUpdatesQuitInstallResult({ ok: true })).toEqual({ ok: true });
    expect(parseUpdatesQuitInstallResult({ ok: false, reason: 'failed' })).toEqual({
      ok: false,
      reason: 'failed',
    });
  });
});

describe('parseUpdatesGetStatusResult', () => {
  it('δέχεται active packaged status', () => {
    expect(
      parseUpdatesGetStatusResult({
        supported: true,
        active: true,
        currentVersion: '0.1.0',
      })
    ).toEqual({ supported: true, active: true, currentVersion: '0.1.0' });
  });

  it('απορρίπτει κενή έκδοση', () => {
    expect(
      parseUpdatesGetStatusResult({ supported: true, active: false, currentVersion: '  ' })
    ).toBeNull();
  });
});
