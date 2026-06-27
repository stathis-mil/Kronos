import type { TFunction } from 'i18next';

type CommonT = TFunction<'common', undefined>;

export function clientsImportError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'duplicate_afm':
      return t('clients.errors.import.duplicate_afm');
    case 'invalid_snapshot':
      return t('clients.errors.import.invalid_snapshot');
    case 'parse_failed':
      return t('clients.errors.import.parse_failed');
    case 'read_failed':
      return t('clients.errors.import.read_failed');
    case 'unsupported_file':
      return t('clients.errors.import.unsupported_file');
    case 'invalid_obligation_tx':
      return t('clients.errors.import.invalid_obligation_tx');
    default:
      return code ? t('errors.withCode', { code }) : t('errors.unknown');
  }
}

export function clientsMutationError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'duplicate_afm':
      return t('clients.errors.mutation.duplicate_afm');
    case 'not_found':
      return t('clients.errors.mutation.not_found');
    case 'invalid':
      return t('clients.errors.mutation.invalid');
    default:
      return code ? t('errors.withCode', { code }) : t('errors.unknown');
  }
}

export function clientsExportZipError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'client_not_found':
      return t('clients.errors.exportZip.client_not_found');
    case 'invalid':
      return t('clients.errors.exportZip.invalid');
    case 'zip_failed':
      return t('clients.errors.exportZip.zip_failed');
    case 'write_failed':
      return t('clients.errors.exportZip.write_failed');
    default:
      return code ? t('errors.failureWithCode', { code }) : t('errors.failure');
  }
}

export function clientsExportSnapshotError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'client_not_found':
      return t('clients.errors.exportSnap.client_not_found');
    case 'invalid':
      return t('clients.errors.exportSnap.invalid');
    case 'write_failed':
      return t('clients.errors.exportSnap.write_failed');
    default:
      return code ? t('errors.failureWithCode', { code }) : t('errors.failure');
  }
}

export function obligationsError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'invalid':
      return t('obligations.errors.invalid');
    case 'not_found':
      return t('obligations.errors.not_found');
    case 'client_not_found':
      return t('obligations.errors.client_not_found');
    default:
      return code ? code : t('obligations.errors.generic');
  }
}

export function documentsError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'invalid':
      return t('documents.errors.invalid');
    case 'not_found':
      return t('documents.errors.not_found');
    case 'unlink_failed':
      return t('documents.errors.unlink_failed');
    case 'client_not_found':
      return t('documents.errors.client_not_found');
    case 'cancelled':
      return '';
    case 'copy_failed':
      return t('documents.errors.copy_failed');
    case 'not_a_file':
      return t('documents.errors.not_a_file');
    case 'read_failed':
      return t('documents.errors.read_failed');
    case 'path_not_managed':
      return t('documents.errors.path_not_managed');
    case 'file_missing':
      return t('documents.errors.file_missing');
    case 'open_failed':
      return t('documents.errors.open_failed');
    default:
      return code ? code : t('documents.errors.generic');
  }
}

export function fullBackupError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'read_failed':
      return t('backup.errors.read_failed');
    case 'missing_db':
      return t('backup.errors.missing_db');
    case 'not_sqlite':
      return t('backup.errors.not_sqlite');
    case 'zip_failed':
      return t('backup.errors.zip_failed');
    case 'db_backup_failed':
      return t('backup.errors.db_backup_failed');
    case 'restore_failed':
      return t('backup.errors.restore_failed');
    default:
      return code ? t('errors.errorWithCode', { code }) : t('errors.unknown');
  }
}

export function peekBackupError(code: string | undefined, t: CommonT): string {
  switch (code) {
    case 'read_failed':
      return fullBackupError('read_failed', t);
    default:
      return code ? t('errors.errorWithCode', { code }) : t('backup.peekUnreadable');
  }
}
