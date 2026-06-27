# Kronos — οδηγός για ενσωμάτωση GR / premium

Αυτό το αρχείο **δεν** ενεργοποιεί αυτόματα κρατικές πλατφόρμες· ορίζει **τι** συνήθως απαιτείται για ένα commercial σύστημα στην ελληνική αγορά.

## 1) myDATA / e-Invoicing / ΓΓΠΣ (AADE)
- APIs με πιστοποίηση (κλειδιά, mTLS, OAuth όπου ισχύει).
- Απαιτούνται: νομική ανάλυση συμβολαίου με πελάτη, DPA, audit trail συμμόρφωσης.
- Προτεινόμενο technical stack: .NET + HttpClient, εξωτερικοί adapters + tests με sandbox.

## 2) Αντικατάσταση SQLite με server DB
- Για πολλαπλά τερματικά / DR: **PostgreSQL** ή **SQL Server** με ξεκάθαρο data ownership.
- Η τρέχουσα αρχιτεκτονική (static services) χρειάζεται **περαιτέρω** refactoring για true multi-tenant.

## 3) SBOM & ασφάλεια third-party
- CycloneDX στο CI, Dependabot, σταθεροποίηση εκδόσεων (pinning).

## 4) Compliance (GDPR)
- Καταγραφή processing activities, DPA template προς τελικούς πελάτες γραφείου.

Η ενότητα 1–2 είναι **εκτός** του τρέχοντος desktop πεδίου· προτείνεται ως product roadmap με χωριστό budget.

## 5) Ήδη υλοποιημένα στο Kronos (desktop, δεν αντικαθιστούν AADE)
- **Ασφάλεια σύνδεσης:** αποτυχημένες προσπάθειες, lockout, migration `002_AddUserLoginLockout.sql`· audit αποθήκευσης ρυθμίσεων ασφάλειας/UI/backup (`AuditService.ActionAppSettings`).
- **Κλείδωμα αδράνειας:** `SessionIdleLockMinutes` (Windows global input) + `SessionLockWindow` με επαλήθευση κωδικού.
- **Backup JSON / ZIP:** `SchemaVersion` / format, εξαίρεση χρηστών από export· `ImportFromJson`· `ImportFromZip` (επαναφορά DB+Documents) + integration test round-trip.
- **Λίστα πελατών:** server-side `GetClientsPage` + σελιδοποίηση.
- **CI & εξαρτήσεις:** `.github/workflows/ci.yml` (NuGet cache via `setup-dotnet`, build, `Kronos.Tests`, FlaUI E2E, publish)· non-blocking `dotnet list package --vulnerable`· `.github/dependabot.yml` (NuGet + GitHub Actions, grouped PRs όπου εφαρμόζεται).
- **Εργαλεία dev:** `CONTRIBUTING.md`· issue templates· root `.editorconfig`· `*.slnx` → CLI συχνά **.NET 9+ SDK** (VS: χωρίς)· `build.ps1` (fallback `Kronos.csproj`)· `SECURITY.md`· `docs/GDPR_DATA_PROCESSING_GR.md` (template)· CI: `dotnet format --verify-no-changes` (non-blocking).
- **E2E / UI:** `AutomationId` για `KronosNav_Clients`, `KronosPage_Clients`· `E2EUiHelpers` + traits `E2E=Smoke` (login) / `E2E=Extended` (Πελάτες). Στο GitHub Actions το default τρέχει μόνο Smoke· Extended σε `push` σε `main`/`master` ή `workflow_dispatch`.
