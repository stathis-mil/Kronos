# Contributing to Kronos

Χρήσιμο για συνεισφορά κώδικα, δοκιμές και issues.

## Build

- Πλήρης λύση: `dotnet restore Kronos.slnx` και `dotnet build Kronos.slnx` (συνήθως χρειάζεται **.NET 9 SDK** για το `*.slnx` από CLI).
- Εναλλακτικά: `.\build.ps1` (Windows) ή `dotnet build Kronos.csproj`.
- Προαπαιτούμενο για WPF: **net8.0-windows** workload / Windows.

## Tests

```text
dotnet test tests/Kronos.Tests/Kronos.Tests.csproj -c Release
```

E2E (FlaUI, μόνο Windows — απαιτεί χτισμένο `Kronos.exe`):

```text
dotnet test tests/Kronos.E2E/Kronos.E2E.csproj -c Release --filter "E2E=Smoke"
```

Extended: `--filter "E2E=Extended"`. Env: `KRONOS_E2E=1`, `BUILD_CONFIGURATION=Release`.

## Kronos Desktop (Electron + React)

Στο υποκατάλογο `desktop/`: προαπαιτείται **Node.js ≥ 20**. Διαφοροποίησε ποιος PR αλλάζει τον desktop κώδικα:

```powershell
cd desktop
npm ci
npm run ci
```

Το `npm run ci` τρέχει ESLint, Prettier (--check), typecheck και Vitest συν υπαγόρευση build σφάλματος. Το πρακτικό `npm run dev` ανοίγει Next και το παράθυρο Electron.

## Style

- Root `.editorconfig` — UTF-8, κενά 4 για C#.
- Προαιρετικά: `dotnet format` πριν από PR (το CI μπορεί να τρέχει `verify-no-changes` ως οδηγό).

## Pull requests

- Μικρά, εστιασμένα PR· describe τι αλλάζει και γιατί.
- Αν αγγίζει ασφάλεια / δεδομένα, δες `SECURITY.md`.
