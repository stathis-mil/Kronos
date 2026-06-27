# Database migrations

Μελλοντικές schema αλλαγές προστίθενται εδώ ως αριθμημένα SQL αρχεία και
εκτελούνται αυτόματα από το `MigrationRunner` μετά τον αρχικό σχηματισμό
της βάσης από το `DatabaseService.InitializeDatabase()`.

## Κανόνες

1. Ονοματοδοσία: `NNN_PerigrafiMigration.sql` (π.χ. `001_AddClientsAuditTable.sql`).
2. Αύξουσα σειρά εκτέλεσης. Αφού εκτελεστεί ένα migration, ΔΕΝ τροποποιείται —
   φτιάχνουμε καινούριο με επόμενο αριθμό.
3. Κάθε migration σε δικό του transaction (το διαχειρίζεται το DbUp).
4. Ελέγξτε idempotency όπου είναι λογικό (π.χ. `CREATE TABLE IF NOT EXISTS`).
5. Το DbUp κρατά metadata στον πίνακα `SchemaVersions`.

## Παραδείγματα

```sql
-- 001_AddClientsAuditTable.sql
CREATE TABLE IF NOT EXISTS ClientsAudit (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ClientId INTEGER NOT NULL,
    Action TEXT NOT NULL,
    PerformedBy INTEGER,
    PerformedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (ClientId) REFERENCES Clients(Id) ON DELETE CASCADE
);
```
