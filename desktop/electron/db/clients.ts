import { openDatabase } from './database';
import type Database from 'better-sqlite3';
import type {
  ClientCreateResult,
  ClientEntity,
  ClientGetResult,
  ClientListPayload,
  ClientListResult,
  ClientMutationResult,
  ClientSavePayload,
} from '../../shared/ipc';

function n(s: string | undefined): string | null {
  if (s === undefined) return null;
  const t = s.trim();
  return t === '' ? null : t;
}

function mapFullRow(r: Record<string, unknown>): ClientEntity {
  return {
    Id: Number(r.Id),
    Name: String(r.Name),
    AFM: String(r.AFM),
    Email: r.Email == null ? null : String(r.Email),
    Phone: r.Phone == null ? null : String(r.Phone),
    Phone2: r.Phone2 == null ? null : String(r.Phone2),
    Cellphone: r.Cellphone == null ? null : String(r.Cellphone),
    JobAddress: r.JobAddress == null ? null : String(r.JobAddress),
    JobCity: r.JobCity == null ? null : String(r.JobCity),
    JobPostcode: r.JobPostcode == null ? null : String(r.JobPostcode),
    HomeAddress: r.HomeAddress == null ? null : String(r.HomeAddress),
    HomeCity: r.HomeCity == null ? null : String(r.HomeCity),
    HomePostcode: r.HomePostcode == null ? null : String(r.HomePostcode),
    Address: r.Address == null ? null : String(r.Address),
    DOY: r.DOY == null ? null : String(r.DOY),
    Job: r.Job == null ? null : String(r.Job),
    AMKA: r.AMKA == null ? null : String(r.AMKA),
    IBAN: r.IBAN == null ? null : String(r.IBAN),
    Bank: r.Bank == null ? null : String(r.Bank),
    Notes: r.Notes == null ? null : String(r.Notes),
    TaxisUsername: r.TaxisUsername == null ? null : String(r.TaxisUsername),
    TaxisPassword: r.TaxisPassword == null ? null : String(r.TaxisPassword),
    IntrastatUsername: r.IntrastatUsername == null ? null : String(r.IntrastatUsername),
    IntrastatPassword: r.IntrastatPassword == null ? null : String(r.IntrastatPassword),
    EstateUsername: r.EstateUsername == null ? null : String(r.EstateUsername),
    EstatePassword: r.EstatePassword == null ? null : String(r.EstatePassword),
    OAEEUsername: r.OAEEUsername == null ? null : String(r.OAEEUsername),
    OAEEPassword: r.OAEEPassword == null ? null : String(r.OAEEPassword),
    OAEDUsername: r.OAEDUsername == null ? null : String(r.OAEDUsername),
    OAEDPassword: r.OAEDPassword == null ? null : String(r.OAEDPassword),
    GEMHUsername: r.GEMHUsername == null ? null : String(r.GEMHUsername),
    GEMHPassword: r.GEMHPassword == null ? null : String(r.GEMHPassword),
    CloudUsername: r.CloudUsername == null ? null : String(r.CloudUsername),
    KEAOUsername: r.KEAOUsername == null ? null : String(r.KEAOUsername),
    KEAOPassword: r.KEAOPassword == null ? null : String(r.KEAOPassword),
    CreatedAt: String(r.CreatedAt),
  };
}

function isDuplicateKey(e: unknown): boolean {
  if (!(e instanceof Error)) return false;
  const m = e.message;
  return m.includes('UNIQUE') && m.includes('AFM');
}

export function clientsList(payload: ClientListPayload): ClientListResult {
  try {
    const db = openDatabase();
    const raw = (payload.search ?? '').trim().replace(/[%_]/g, '');
    const lim = Math.min(Math.max(Number(payload.limit ?? 25) || 25, 1), 100);
    const off = Math.max(Number(payload.offset ?? 0) || 0, 0);

    if (raw === '') {
      const total = (db.prepare('SELECT COUNT(*) AS c FROM Clients').get() as { c: number }).c;
      const rows = db
        .prepare(
          `SELECT Id, Name, AFM, Email, Phone
           FROM Clients
           ORDER BY Name COLLATE NOCASE
           LIMIT ? OFFSET ?`
        )
        .all(lim, off) as {
        Id: number;
        Name: string;
        AFM: string;
        Email: string | null;
        Phone: string | null;
      }[];
      return { ok: true, rows, total };
    }

    const pattern = `%${raw}%`;
    const total = (
      db
        .prepare(
          `SELECT COUNT(*) AS c FROM Clients
           WHERE Name LIKE ? OR AFM LIKE ?
              OR IFNULL(Phone,'') LIKE ? OR IFNULL(Email,'') LIKE ?`
        )
        .get(pattern, pattern, pattern, pattern) as { c: number }
    ).c;

    const rows = db
      .prepare(
        `SELECT Id, Name, AFM, Email, Phone
         FROM Clients
         WHERE Name LIKE ? OR AFM LIKE ?
            OR IFNULL(Phone,'') LIKE ? OR IFNULL(Email,'') LIKE ?
         ORDER BY Name COLLATE NOCASE
         LIMIT ? OFFSET ?`
      )
      .all(pattern, pattern, pattern, pattern, lim, off) as {
      Id: number;
      Name: string;
      AFM: string;
      Email: string | null;
      Phone: string | null;
    }[];

    return { ok: true, rows, total };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, rows: [], total: 0, error: msg };
  }
}

export function clientsGet(id: number): ClientGetResult {
  try {
    if (!Number.isFinite(id) || id < 1) {
      return { ok: false, error: 'invalid' };
    }
    const db = openDatabase();
    const r = db.prepare('SELECT * FROM Clients WHERE Id = ?').get(id) as Record<string, unknown> | undefined;
    if (!r) return { ok: false, error: 'not_found' };
    return { ok: true, client: mapFullRow(r) };
  } catch (e) {
    const msg = e instanceof Error ? e.message : String(e);
    return { ok: false, error: msg };
  }
}

function runInsert(db: Database.Database, p: ClientSavePayload): ClientCreateResult {
  try {
    const r = db
      .prepare(
        `INSERT INTO Clients (
           Name, AFM, Email, Phone, Phone2, Cellphone,
           JobAddress, JobCity, JobPostcode,
           HomeAddress, HomeCity, HomePostcode,
           Address, DOY, Job, AMKA, IBAN, Bank, Notes,
           TaxisUsername, TaxisPassword,
           IntrastatUsername, IntrastatPassword,
           EstateUsername, EstatePassword,
           OAEEUsername, OAEEPassword,
           OAEDUsername, OAEDPassword,
           GEMHUsername, GEMHPassword,
           CloudUsername, KEAOUsername, KEAOPassword
         )
         VALUES (
           @Name, @AFM, @Email, @Phone, @Phone2, @Cellphone,
           @JobAddress, @JobCity, @JobPostcode,
           @HomeAddress, @HomeCity, @HomePostcode,
           @Address, @DOY, @Job, @AMKA, @IBAN, @Bank, @Notes,
           @TaxisUsername, @TaxisPassword,
           @IntrastatUsername, @IntrastatPassword,
           @EstateUsername, @EstatePassword,
           @OAEEUsername, @OAEEPassword,
           @OAEDUsername, @OAEDPassword,
           @GEMHUsername, @GEMHPassword,
           @CloudUsername, @KEAOUsername, @KEAOPassword
         )`
      )
      .run({
        Name: p.Name.trim(),
        AFM: p.AFM.trim(),
        Email: n(p.Email),
        Phone: n(p.Phone),
        Phone2: n(p.Phone2),
        Cellphone: n(p.Cellphone),
        JobAddress: n(p.JobAddress),
        JobCity: n(p.JobCity),
        JobPostcode: n(p.JobPostcode),
        HomeAddress: n(p.HomeAddress),
        HomeCity: n(p.HomeCity),
        HomePostcode: n(p.HomePostcode),
        Address: n(p.Address),
        DOY: n(p.DOY),
        Job: n(p.Job),
        AMKA: n(p.AMKA),
        IBAN: n(p.IBAN),
        Bank: n(p.Bank),
        Notes: n(p.Notes),
        TaxisUsername: n(p.TaxisUsername),
        TaxisPassword: n(p.TaxisPassword),
        IntrastatUsername: n(p.IntrastatUsername),
        IntrastatPassword: n(p.IntrastatPassword),
        EstateUsername: n(p.EstateUsername),
        EstatePassword: n(p.EstatePassword),
        OAEEUsername: n(p.OAEEUsername),
        OAEEPassword: n(p.OAEEPassword),
        OAEDUsername: n(p.OAEDUsername),
        OAEDPassword: n(p.OAEDPassword),
        GEMHUsername: n(p.GEMHUsername),
        GEMHPassword: n(p.GEMHPassword),
        CloudUsername: n(p.CloudUsername),
        KEAOUsername: n(p.KEAOUsername),
        KEAOPassword: n(p.KEAOPassword),
      });
    return { ok: true, id: Number(r.lastInsertRowid) };
  } catch (e) {
    if (isDuplicateKey(e)) return { ok: false, error: 'duplicate_afm' };
    throw e;
  }
}

export function clientsInsertWithDb(
  instance: Database.Database,
  payload: ClientSavePayload
): ClientCreateResult {
  if (!payload.Name?.trim() || !payload.AFM?.trim()) {
    return { ok: false as const, error: 'invalid' as const };
  }
  return runInsert(instance, payload);
}

export function clientsCreate(payload: ClientSavePayload): ClientCreateResult {
  try {
    const db = openDatabase();
    return clientsInsertWithDb(db, payload);
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function clientsUpdate(id: number, payload: ClientSavePayload): ClientMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1 || !payload.Name?.trim() || !payload.AFM?.trim()) {
      return { ok: false, error: 'invalid' };
    }
    const db = openDatabase();
    const exists = db.prepare('SELECT 1 FROM Clients WHERE Id = ?').get(id);
    if (!exists) return { ok: false, error: 'not_found' };
    try {
      db.prepare(
        `UPDATE Clients SET
           Name = @Name, AFM = @AFM, Email = @Email, Phone = @Phone, Phone2 = @Phone2, Cellphone = @Cellphone,
           JobAddress = @JobAddress, JobCity = @JobCity, JobPostcode = @JobPostcode,
           HomeAddress = @HomeAddress, HomeCity = @HomeCity, HomePostcode = @HomePostcode,
           Address = @Address, DOY = @DOY, Job = @Job, AMKA = @AMKA, IBAN = @IBAN, Bank = @Bank, Notes = @Notes,
           TaxisUsername = @TaxisUsername, TaxisPassword = @TaxisPassword,
           IntrastatUsername = @IntrastatUsername, IntrastatPassword = @IntrastatPassword,
           EstateUsername = @EstateUsername, EstatePassword = @EstatePassword,
           OAEEUsername = @OAEEUsername, OAEEPassword = @OAEEPassword,
           OAEDUsername = @OAEDUsername, OAEDPassword = @OAEDPassword,
           GEMHUsername = @GEMHUsername, GEMHPassword = @GEMHPassword,
           CloudUsername = @CloudUsername, KEAOUsername = @KEAOUsername, KEAOPassword = @KEAOPassword
         WHERE Id = @Id`
      ).run({
        Id: id,
        Name: payload.Name.trim(),
        AFM: payload.AFM.trim(),
        Email: n(payload.Email),
        Phone: n(payload.Phone),
        Phone2: n(payload.Phone2),
        Cellphone: n(payload.Cellphone),
        JobAddress: n(payload.JobAddress),
        JobCity: n(payload.JobCity),
        JobPostcode: n(payload.JobPostcode),
        HomeAddress: n(payload.HomeAddress),
        HomeCity: n(payload.HomeCity),
        HomePostcode: n(payload.HomePostcode),
        Address: n(payload.Address),
        DOY: n(payload.DOY),
        Job: n(payload.Job),
        AMKA: n(payload.AMKA),
        IBAN: n(payload.IBAN),
        Bank: n(payload.Bank),
        Notes: n(payload.Notes),
        TaxisUsername: n(payload.TaxisUsername),
        TaxisPassword: n(payload.TaxisPassword),
        IntrastatUsername: n(payload.IntrastatUsername),
        IntrastatPassword: n(payload.IntrastatPassword),
        EstateUsername: n(payload.EstateUsername),
        EstatePassword: n(payload.EstatePassword),
        OAEEUsername: n(payload.OAEEUsername),
        OAEEPassword: n(payload.OAEEPassword),
        OAEDUsername: n(payload.OAEDUsername),
        OAEDPassword: n(payload.OAEDPassword),
        GEMHUsername: n(payload.GEMHUsername),
        GEMHPassword: n(payload.GEMHPassword),
        CloudUsername: n(payload.CloudUsername),
        KEAOUsername: n(payload.KEAOUsername),
        KEAOPassword: n(payload.KEAOPassword),
      });
      return { ok: true };
    } catch (e) {
      if (isDuplicateKey(e)) return { ok: false, error: 'duplicate_afm' };
      throw e;
    }
  } catch {
    return { ok: false, error: 'invalid' };
  }
}

export function clientsDelete(id: number): ClientMutationResult {
  try {
    if (!Number.isFinite(id) || id < 1) return { ok: false, error: 'invalid' };
    const db = openDatabase();
    const r = db.prepare('DELETE FROM Clients WHERE Id = ?').run(id);
    if (r.changes === 0) return { ok: false, error: 'not_found' };
    return { ok: true };
  } catch {
    return { ok: false, error: 'invalid' };
  }
}
