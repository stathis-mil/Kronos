/**
 * Επικύρωση payloads IPC μέσω Zod · κοινοί κανόνες ανάμεσα σε validators και δοκιμές μονάδας.
 */

import { z } from 'zod';

/** Ακέραια Id μέχρι ρητή οροφή JDBC/SQLite. */
export const idPositive = z.coerce.number().int().min(1).max(2147483647);

const optionalPaging = {
  limit: z.coerce.number().int().min(1).max(100000).optional(),
  offset: z.coerce.number().int().min(0).max(50000000).optional(),
};

export const TryLoginPayloadSchema = z
  .object({
    username: z.string(),
    password: z.string(),
  })
  .strict();

export const ChangePasswordPayloadSchema = z
  .object({
    username: z.string(),
    currentPassword: z.string(),
    newPassword: z.string(),
  })
  .strict();

export const ClientListPayloadSchema = z
  .object({
    search: z.string().max(4096).optional(),
    ...optionalPaging,
  })
  .strict();

export const ClientGetPayloadSchema = z.object({ id: idPositive }).strict();

const clientFields = {
  Name: z.string().max(4096),
  AFM: z.string().max(32),
  Email: z.string().max(1024).optional(),
  Phone: z.string().max(128).optional(),
  Phone2: z.string().max(128).optional(),
  Cellphone: z.string().max(128).optional(),
  JobAddress: z.string().max(2048).optional(),
  JobCity: z.string().max(512).optional(),
  JobPostcode: z.string().max(64).optional(),
  HomeAddress: z.string().max(2048).optional(),
  HomeCity: z.string().max(512).optional(),
  HomePostcode: z.string().max(64).optional(),
  Address: z.string().max(2048).optional(),
  DOY: z.string().max(256).optional(),
  Job: z.string().max(512).optional(),
  AMKA: z.string().max(32).optional(),
  IBAN: z.string().max(64).optional(),
  Bank: z.string().max(256).optional(),
  Notes: z.string().max(32000).optional(),
  TaxisUsername: z.string().max(512).optional(),
  TaxisPassword: z.string().max(2048).optional(),
  IntrastatUsername: z.string().max(512).optional(),
  IntrastatPassword: z.string().max(2048).optional(),
  EstateUsername: z.string().max(512).optional(),
  EstatePassword: z.string().max(2048).optional(),
  OAEEUsername: z.string().max(512).optional(),
  OAEEPassword: z.string().max(2048).optional(),
  OAEDUsername: z.string().max(512).optional(),
  OAEDPassword: z.string().max(2048).optional(),
  GEMHUsername: z.string().max(512).optional(),
  GEMHPassword: z.string().max(2048).optional(),
  CloudUsername: z.string().max(1024).optional(),
  KEAOUsername: z.string().max(512).optional(),
  KEAOPassword: z.string().max(512).optional(),
};

export const ClientSavePayloadSchema = z.object(clientFields).strict();

export const ClientUpdatePayloadSchema = z
  .object({
    ...clientFields,
    id: idPositive,
  })
  .strict();

export const ClientDeletePayloadSchema = z.object({ id: idPositive }).strict();

export const ClientExportPayloadSchema = z.object({ clientId: idPositive }).strict();

export const ObligationListPayloadSchema = z
  .object({
    clientId: z.coerce.number().int().min(0),
    search: z.string().max(4096).optional(),
    ...optionalPaging,
  })
  .strict();

export const ObligationGetPayloadSchema = z.object({ id: idPositive }).strict();

export const ObligationSaveFieldsSchema = z
  .object({
    Title: z.string().max(2048),
    Category: z.string().max(512),
    DueDate: z.string().max(64),
    Status: z.string().max(256),
    Notes: z.string().max(16000).optional(),
  })
  .strict();

export const ObligationCreatePayloadSchema = ObligationSaveFieldsSchema.and(
  z.object({ clientId: idPositive }).strict()
);

export const ObligationUpdatePayloadSchema = ObligationSaveFieldsSchema.and(
  z.object({ id: idPositive }).strict()
);

export const ObligationDeletePayloadSchema = z.object({ id: idPositive }).strict();

export const DocumentListPayloadSchema = z
  .object({
    clientId: z.coerce.number().int().min(0),
    search: z.string().max(4096).optional(),
    ...optionalPaging,
  })
  .strict();

export const DocumentGetPayloadSchema = z.object({ id: idPositive }).strict();

export const DocumentImportPayloadSchema = z
  .object({
    clientId: idPositive,
    description: z.string().max(8192).optional(),
  })
  .strict();

export const DocumentUpdatePayloadSchema = z
  .object({
    id: idPositive,
    fileName: z.string().max(4096),
    description: z.string().max(8192).nullish(),
  })
  .strict();

export const DocumentDeletePayloadSchema = z.object({ id: idPositive }).strict();

export const DocumentOpenPayloadSchema = z.object({ id: idPositive }).strict();

export const AuditLogListPayloadSchema = z
  .object({
    search: z.string().max(4096).optional(),
    ...optionalPaging,
  })
  .strict();

export const ObligationUpcomingPayloadSchema = z
  .object({
    clientId: z.union([z.null(), idPositive]).optional(),
    withinDays: z.coerce.number().int().min(1).max(366).optional(),
  })
  .strict();

export const ObligationNotifyPayloadSchema = z
  .object({
    force: z.boolean().optional(),
    withinDays: z.coerce.number().int().min(1).max(366).optional(),
    clientId: z.union([z.null(), idPositive]).optional(),
  })
  .strict();

export const ClientsImportTaxSqlFolderPayloadSchema = z
  .object({
    previewOnly: z.boolean().optional(),
  })
  .strict();

export const UsersAdminCreatePayloadSchema = z
  .object({
    username: z.string().min(1).max(255),
    password: z.string().min(1).max(512),
    role: z.enum(['admin', 'accountant']).optional(),
  })
  .strict();

export const UsersAdminDeletePayloadSchema = z.object({ id: idPositive }).strict();

export const UsersAdminSetPasswordPayloadSchema = z
  .object({
    userId: idPositive,
    newPassword: z.string().min(1).max(512),
    mustChangePassword: z.boolean().optional(),
  })
  .strict();

/** Ο renderer στέλνει συχνά `undefined` για προαιρετικά payloads → `{}` αν `emptyFallback: 'object'`. */
export function ipcParse<S extends z.ZodTypeAny>(
  schema: S,
  raw: unknown,
  emptyFallback: 'object' | 'none' = 'object'
): z.infer<S> | null {
  const input = emptyFallback === 'object' && (raw === undefined || raw === null) ? {} : raw;
  const p = schema.safeParse(input);
  return p.success ? p.data : null;
}
