-- Kronos desktop — initial schema (offline-first SQLite)
-- Aligns with legacy WPF app tables (core columns). Μελλοντικά: πλήρης parity / credentials columns.

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Users (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT UNIQUE NOT NULL,
    PasswordHash TEXT NOT NULL,
    Role TEXT NOT NULL DEFAULT 'accountant',
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    MustChangePassword INTEGER NOT NULL DEFAULT 0,
    PasswordChangedAt TEXT,
    FailedLoginCount INTEGER NOT NULL DEFAULT 0,
    LockoutUntilUtc TEXT NULL
);

CREATE TABLE IF NOT EXISTS Clients (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    AFM TEXT UNIQUE NOT NULL,
    Email TEXT,
    Phone TEXT,
    Phone2 TEXT,
    Cellphone TEXT,
    JobAddress TEXT,
    JobCity TEXT,
    JobPostcode TEXT,
    HomeAddress TEXT,
    HomeCity TEXT,
    HomePostcode TEXT,
    Address TEXT,
    DOY TEXT,
    Job TEXT,
    AMKA TEXT,
    IBAN TEXT,
    Bank TEXT,
    Notes TEXT,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS Obligations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ClientId INTEGER NOT NULL,
    Title TEXT NOT NULL,
    Category TEXT NOT NULL DEFAULT 'Άλλο',
    DueDate TEXT NOT NULL,
    Status TEXT NOT NULL DEFAULT 'pending',
    Notes TEXT,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (ClientId) REFERENCES Clients(Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Documents (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ClientId INTEGER NOT NULL,
    FileName TEXT NOT NULL,
    FilePath TEXT NOT NULL,
    UploadDate TEXT NOT NULL DEFAULT (datetime('now')),
    Description TEXT,
    FOREIGN KEY (ClientId) REFERENCES Clients(Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS AuditLogs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Timestamp TEXT NOT NULL DEFAULT (datetime('now')),
    Username TEXT NOT NULL,
    Action TEXT NOT NULL,
    EntityType TEXT NOT NULL,
    EntityId INTEGER,
    Details TEXT
);

CREATE INDEX IF NOT EXISTS IX_AuditLogs_Timestamp ON AuditLogs(Timestamp);
CREATE INDEX IF NOT EXISTS IX_AuditLogs_Entity ON AuditLogs(EntityType, EntityId);
