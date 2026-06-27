# Kronos

> **«Καμιά προθεσμία δεν σου ξεφεύγει.»**

Kronos είναι ένα Windows desktop σύστημα διαχείρισης φορολογικών υποχρεώσεων για λογιστικά γραφεία και φοροτεχνικούς, εμπνευσμένο από εφαρμογές τύπου TaxSystem της EpsilonNet. Υλοποιήθηκε με native UI σε C# + WPF, με ενσωματωμένη SQLite βάση.

## Τεχνολογίες

- **C#** (.NET 8.0)
- **WPF** (Windows Presentation Foundation)
- **SQLite** (file-based database)
- **BCrypt** (password hashing)

Υπάρχει επίσης **Electron + React + SQLite** στο υποκατάλογο [`desktop/`](desktop/) για offline-first διαχείριση (βλ. [`desktop/README.md`](desktop/README.md)). Εκεί μπορείτε να **εισαγάγετε πελάτες από MSSMS/scripts** μέσω φακέλου `dbo.*.Table.sql` (legacy Tax ή αντίγραφό του), ή από όλο τον παραδοσιακό WPF κόσμο με εισαγωγή πλήρους αντιγράφου / εργαλείων που περιγράφονται στο ίδιο README.

## Δομή Project

```
/Kronos  (root — WPF app: Kronos.csproj, solution: Kronos.slnx)
  /tools/Kronos.Cli  (headless CLI + Docker)
  /tests/Kronos.Tests
  /Data
    taxsystem.db (SQLite)
  /Documents
  /Backups
  /Views
    /Pages
      DashboardPage.xaml
      ClientsPage.xaml
      ObligationsPage.xaml
      DocumentsPage.xaml
      SettingsPage.xaml
    LoginWindow.xaml
    MainWindow.xaml
  /ViewModels
  /Models
  /Services
    AuthService.cs
    ClientService.cs
    ObligationsService.cs
    DocumentsService.cs
    BackupService.cs
    DatabaseService.cs
  App.xaml
  MainWindow.xaml
```

## Αρχική Ρύθμιση

### Προαπαιτούμενα

- **.NET 8 Runtime** (για τρέξιμο)· **.NET 8 SDK** ελάχιστο — για `dotnet` με αρχείο `Kronos.slnx` χρειάζεσαι συχνά **.NET 9+ SDK** (αναγνώριση `*.slnx` από γραμμή εντολών). Visual Studio 2022 17.8+ ανοίγει τη λύση χωρίς πρόβλημα.
- Visual Studio 2022 ή VS Code με C# extension

### Εγκατάσταση

1. Κλωνοποιήστε ή κατεβάστε το project
2. Ανοίξτε το terminal στο root directory
3. Εκτελέστε:

```bash
dotnet restore Kronos.slnx
dotnet build Kronos.slnx
dotnet run --project Kronos.csproj
```

## Χρήση

### Default Login (πρώτη εκκίνηση)

- **Username:** `admin`
- **Password:** `admin123` (απαιτείται αλλαγή με την πρώτη σύνδεση, αν ισχύει `Security:ForceAdminPasswordChange`)

### Modules

1. **Authentication** - Login/Logout με BCrypt password hashing
2. **Clients** - CRUD για πελάτες
3. **Obligations** - CRUD υποχρεώσεων ανά πελάτη
4. **Documents** - Upload και διαχείριση αρχείων
5. **Backup** - Export/Import JSON ή ZIP

## Database Schema

### USERS
- Id (INTEGER PRIMARY KEY)
- Username (TEXT UNIQUE)
- PasswordHash (TEXT)
- Role (TEXT: "admin" ή "accountant")
- CreatedAt (DATETIME)

### CLIENTS
- Id (INTEGER PRIMARY KEY)
- Name (TEXT)
- AFM (TEXT UNIQUE)
- Email (TEXT, optional)
- Phone (TEXT, optional)
- Address (TEXT, optional)
- Notes (TEXT, optional)
- CreatedAt (DATETIME)

### OBLIGATIONS
- Id (INTEGER PRIMARY KEY)
- ClientId (INTEGER, FK → Clients)
- Title (TEXT)
- Category (TEXT: "ΦΠΑ", "Ε3", "ΦΜΥ", "Άλλο")
- DueDate (DATETIME)
- Status (TEXT: "pending" ή "completed")
- Notes (TEXT, optional)
- CreatedAt (DATETIME)

### DOCUMENTS
- Id (INTEGER PRIMARY KEY)
- ClientId (INTEGER, FK → Clients)
- FileName (TEXT)
- FilePath (TEXT)
- UploadDate (DATETIME)
- Description (TEXT, optional)

## Build, tests, CI

Λύση: `Kronos.slnx` (ζητά συχνά **.NET 9+ SDK** από `dotnet` CLI) — αν το `restore`/`build` αποτυγχάνει, χτίζε το κύριο project:

```bash
dotnet restore Kronos.slnx
dotnet build Kronos.slnx -c Release
```

ή:

```bash
dotnet build Kronos.csproj -c Release
dotnet test tests/Kronos.Tests/Kronos.Tests.csproj -c Release
```

Σε **Windows** μπορείς `.\build.ps1` (δοκιμάζει `Kronos.slnx`, με **fallback** στο `Kronos.csproj` αν το slnx αποτύχει στο CLI).

- **Ασφάλεια / responsible disclosure:** δες `SECURITY.md`.
- **E2E (FlaUI, μόνο Windows):** `dotnet test tests/Kronos.E2E/Kronos.E2E.csproj -c Release`
  - Όλα: χωρίς `filter`· μόνο login smoke: `--filter "E2E=Smoke"`
  - Πλοήγηση «Πελάτες»: `--filter "E2E=Extended"`
  - Πριν τρέξεις, χτίζεις κάποια φορά το app (`dotnet build` από πάνω). Προαιρετικά: `KRONOS_E2E=1` (αποφυγή αλλαγής default κωδικού) και `BUILD_CONFIGURATION=Release` ώστε να βρεθεί σωστά το `Kronos.exe`.
- **CI:** `.github/workflows/ci.yml` (unit + coverage, E2E, publish σε main, release tags). **Dependabot:** `.github/dependabot.yml`.
- **Κώδικας:** root `.editorconfig` (αλλαγή γραμμών, UTF-8) — `dotnet format` (αν σου ταιριάζει) ακολουθεί αυτά τα defaults.

## Build για Production

```bash
dotnet publish -c Release -r win-x64 --self-contained true
```

Το executable θα βρίσκεται στο `bin/Release/net8.0-windows/win-x64/publish/`

## UI Design

- **Dark Theme** (background #1a1a1a, primary color #e11d48)
- **Sidebar Navigation** - Dashboard, Clients, Obligations, Documents, Settings
- **Responsive Layout** για παράθυρα και panels

## Δυνατότητες

- ✅ Offline-first λειτουργία
- ✅ Local SQLite database (χωρίς ανάγκη SQL Server)
- ✅ Dark, responsive UI
- ✅ Role-based access (admin / accountant)
- ✅ Backup/Export σε JSON ή ZIP
- ✅ File management με τοπικό storage

## Μελλοντικές Επεκτάσεις

- Cross-platform support (Avalonia UI)
- Cloud sync functionality
- Advanced reporting
- Email notifications
- Multi-language support

## Συνεισφορά & issues

- Οδηγίες: `CONTRIBUTING.md`
- Υπεύθυνη ανακοίνωση ευπαθειών: `SECURITY.md`
- Πρότυπο τεκμηρίωσης δεδομένων (εσωτερική χρήση): `docs/GDPR_DATA_PROCESSING_GR.md`

## License

MIT License

