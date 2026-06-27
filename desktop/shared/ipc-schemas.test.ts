import { describe, expect, it } from 'vitest';
import {
  ClientGetPayloadSchema,
  ClientListPayloadSchema,
  ClientsImportTaxSqlFolderPayloadSchema,
  ipcParse,
  TryLoginPayloadSchema,
  UsersAdminCreatePayloadSchema,
  UsersAdminDeletePayloadSchema,
  UsersAdminSetPasswordPayloadSchema,
} from './ipc-schemas';

describe('ipcParse / schemas', () => {
  it('accepts επικράτους ClientList payloads', () => {
    expect(ipcParse(ClientListPayloadSchema, undefined)).toEqual({});
    expect(ipcParse(ClientListPayloadSchema, { search: 'α', limit: 10 })).toEqual({
      search: 'α',
      limit: 10,
    });
  });

  it('απορρίπτει Εξω επιπλέον κλειδιά (strict)', () => {
    expect(ipcParse(ClientListPayloadSchema, { evil: true })).toBeNull();
  });

  it('αρνείται επικύρωση σε ClientGet χωρίς id', () => {
    expect(ipcParse(ClientGetPayloadSchema, {}, 'none')).toBeNull();
  });

  it('μετατρέπει ακέραιο id σε αριθμό', () => {
    const p = ipcParse(ClientGetPayloadSchema, { id: '42' }, 'none');
    expect(p).toEqual({ id: 42 });
  });

  it('TryLogin υποδοχής πεδία', () => {
    const r = TryLoginPayloadSchema.safeParse({ username: 'u', password: 'p' });
    expect(r.success).toBe(true);
    expect(TryLoginPayloadSchema.safeParse({}).success).toBe(false);
  });

  it('ClientsImportTaxSqlFolder (προαιρετικό previewOnly)', () => {
    expect(ipcParse(ClientsImportTaxSqlFolderPayloadSchema, undefined)).toEqual({});
    expect(ipcParse(ClientsImportTaxSqlFolderPayloadSchema, { previewOnly: true }, 'none')).toEqual({
      previewOnly: true,
    });
  });

  it('είσοδοι admin χρηστών (strict payloads)', () => {
    expect(ipcParse(UsersAdminDeletePayloadSchema, { id: 3 }, 'none')).toEqual({ id: 3 });
    expect(ipcParse(UsersAdminDeletePayloadSchema, {}, 'none')).toBeNull();
    expect(
      ipcParse(UsersAdminCreatePayloadSchema, { username: 'a', password: 'x'.repeat(8) }, 'none')
    ).toEqual({
      username: 'a',
      password: 'xxxxxxxx',
    });
    expect(
      ipcParse(
        UsersAdminSetPasswordPayloadSchema,
        { userId: 1, newPassword: 'x'.repeat(8), mustChangePassword: true },
        'none'
      )
    ).toEqual({ userId: 1, newPassword: 'xxxxxxxx', mustChangePassword: true });
  });
});
