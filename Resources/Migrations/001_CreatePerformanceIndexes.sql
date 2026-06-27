-- ===========================================================================
-- Migration 001 — Performance-oriented composite indexes.
--
-- Οι βασικοί single-column indexes δημιουργούνται από το EnsureIndexes του
-- DatabaseService. Εδώ προσθέτουμε composite indexes για κοινές query patterns:
--   • Εκπρόθεσμες: Status + DueDate (μειώνει scan σε pending δεκάδων χιλιάδων).
--   • Documents ανά πελάτη: ClientId + UploadDate DESC (timeline view).
-- Όλα είναι idempotent.
-- ===========================================================================

CREATE INDEX IF NOT EXISTS idx_obligations_status_duedate
    ON Obligations(Status, DueDate);

CREATE INDEX IF NOT EXISTS idx_documents_clientid_uploaddate
    ON Documents(ClientId, UploadDate DESC);

CREATE INDEX IF NOT EXISTS idx_audit_timestamp
    ON AuditLogs(Timestamp DESC);
