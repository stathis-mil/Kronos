-- Performance indexes (port from legacy 001_CreatePerformanceIndexes.sql)

CREATE INDEX IF NOT EXISTS idx_obligations_status_duedate
    ON Obligations(Status, DueDate);

CREATE INDEX IF NOT EXISTS idx_documents_clientid_uploaddate
    ON Documents(ClientId, UploadDate DESC);

CREATE INDEX IF NOT EXISTS idx_audit_timestamp
    ON AuditLogs(Timestamp DESC);
