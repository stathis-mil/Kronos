# Οδηγίες Εκκίνησης Kronos

## Βήμα 1: Ελέγξτε το .NET SDK

Ανοίξτε ένα **νέο** terminal/command prompt και εκτελέστε:

```powershell
dotnet --version
```

Αν δεν είναι εγκατεστημένο, κατεβάστε το από: https://dotnet.microsoft.com/download/dotnet/8.0

## Βήμα 2: Restore Dependencies

Στο root directory του project, εκτελέστε:

```powershell
dotnet restore Kronos.slnx
```

## Βήμα 3: Build το Project

```powershell
dotnet build Kronos.slnx
```

## Βήμα 4: Run την Εφαρμογή

(Δηλώνουμε ρητά το WPF project ώστε να μην εκκινηθεί κατά λάθος το CLI.)

```powershell
dotnet run --project Kronos.csproj
```

---

## Εναλλακτικά: Χρήση Visual Studio

1. Ανοίξτε το `Kronos.csproj` με το Visual Studio 2022
2. Πατήστε F5 ή κάντε click στο "Run" button

---

## Default Login Credentials

- **Username:** `admin`
- **Password:** `admin123`

---

## Αν υπάρχουν Σφάλματα

### Σφάλμα: "Could not find SDK"
- Εγκαταστήστε το .NET 8.0 SDK

### Σφάλμα: Missing packages
- Εκτελέστε `dotnet restore`

### Σφάλμα: Build failed
- Ελέγξτε ότι όλα τα αρχεία είναι στον σωστό φάκελο
- Εκτελέστε `dotnet clean` και μετά `dotnet build`

---

## Build για Release (Executable)

Για να δημιουργήσετε ένα standalone executable:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

Το .exe θα βρίσκεται στο: `bin/Release/net8.0-windows/win-x64/publish/Kronos.exe`

