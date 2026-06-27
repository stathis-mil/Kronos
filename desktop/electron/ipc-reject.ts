/** Σταθερά αντίγραφα για απορρίψεις IPC (ανεξάρτητη σύνοδος / επικύρωση). */

import type {
  AuditLogListResult,
  ClientCreateResult,
  ClientExportResult,
  ClientGetResult,
  ClientImportResult,
  ClientListResult,
  ClientMutationResult,
  DocumentGetResult,
  DocumentImportResult,
  DocumentMutationResult,
  DocumentOpenResult,
  DocumentListResult,
  ObligationCreateResult,
  ObligationGetResult,
  ObligationListResult,
  ObligationMutationResult,
  ObligationNotifyResult,
  ObligationUpcomingResult,
  FullBackupPeekResult,
  FullBackupResult,
} from '../shared/ipc';

const SR = 'session_required' as const;

export function clientListInvalid(): ClientListResult {
  return { ok: false, rows: [], total: 0, error: 'invalid' };
}

export function clientListUnauthorized(): ClientListResult {
  return { ok: false, rows: [], total: 0, error: SR };
}

export function clientGetUnauthorized(): ClientGetResult {
  return { ok: false, error: SR };
}

export function clientGetInvalid(): ClientGetResult {
  return { ok: false, error: 'invalid' };
}

export function clientCreateUnauthorized(): ClientCreateResult {
  return { ok: false, error: SR };
}

export function clientMutationUnauthorized(): ClientMutationResult {
  return { ok: false, error: SR };
}

export function clientExportUnauthorized(error: typeof SR): ClientExportResult {
  return { ok: false, error };
}

export function clientImportUnauthorized(): ClientImportResult {
  return { ok: false, error: SR };
}

export function obligationsListUnauthorized(): ObligationListResult {
  return { ok: false, rows: [], total: 0, error: SR };
}

export function obligationsGetUnauthorized(): ObligationGetResult {
  return { ok: false, error: SR };
}

export function obligationMutationUnauthorized(): ObligationMutationResult {
  return { ok: false, error: SR };
}

export function obligationCreateUnauthorized(): ObligationCreateResult {
  return { ok: false, error: SR };
}

export function documentsListUnauthorized(): DocumentListResult {
  return { ok: false, rows: [], total: 0, error: SR };
}

export function documentsGetUnauthorized(): DocumentGetResult {
  return { ok: false, error: SR };
}

export function documentMutationUnauthorized(): DocumentMutationResult {
  return { ok: false, error: SR };
}

export function documentImportUnauthorized(): DocumentImportResult {
  return { ok: false, error: SR };
}

export function documentOpenUnauthorized(): DocumentOpenResult {
  return { ok: false, error: SR };
}

export function auditListUnauthorized(): AuditLogListResult {
  return { ok: false, rows: [], total: 0, error: SR };
}

export function obligationsUpcomingUnauthorized(): ObligationUpcomingResult {
  return { ok: false, rows: [], error: SR };
}

export function obligationsNotifyUnauthorized(): ObligationNotifyResult {
  return { ok: false, count: 0, shown: false, reason: SR };
}

export function fullBackupUnauthorized(): FullBackupResult {
  return { ok: false, error: SR };
}

export function fullBackupPeekUnauthorized(): FullBackupPeekResult {
  return { ok: false, error: SR };
}
