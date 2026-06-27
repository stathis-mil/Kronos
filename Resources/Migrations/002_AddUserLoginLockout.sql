-- Brute-force lockout (world-class hardening)
ALTER TABLE Users ADD COLUMN FailedLoginCount INTEGER NOT NULL DEFAULT 0;
ALTER TABLE Users ADD COLUMN LockoutUntilUtc TEXT NULL;
