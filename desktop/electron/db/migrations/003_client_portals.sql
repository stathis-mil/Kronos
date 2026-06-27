-- Πύλες / διαπιστωτικά πελατών (ισοτιμία με WPF MigrateClientsTable) — εισαγωγή από Tax πάντα ως plaintext SQLite.

ALTER TABLE Clients ADD COLUMN TaxisUsername TEXT;
ALTER TABLE Clients ADD COLUMN TaxisPassword TEXT;
ALTER TABLE Clients ADD COLUMN IntrastatUsername TEXT;
ALTER TABLE Clients ADD COLUMN IntrastatPassword TEXT;
ALTER TABLE Clients ADD COLUMN EstateUsername TEXT;
ALTER TABLE Clients ADD COLUMN EstatePassword TEXT;
ALTER TABLE Clients ADD COLUMN OAEEUsername TEXT;
ALTER TABLE Clients ADD COLUMN OAEEPassword TEXT;
ALTER TABLE Clients ADD COLUMN OAEDUsername TEXT;
ALTER TABLE Clients ADD COLUMN OAEDPassword TEXT;
ALTER TABLE Clients ADD COLUMN GEMHUsername TEXT;
ALTER TABLE Clients ADD COLUMN GEMHPassword TEXT;
ALTER TABLE Clients ADD COLUMN CloudUsername TEXT;
ALTER TABLE Clients ADD COLUMN KEAOUsername TEXT;
ALTER TABLE Clients ADD COLUMN KEAOPassword TEXT;
