# Οδηγός Εγκατάστασης .NET SDK

## Το πρόβλημα
Το μήνυμα λάθους δείχνει ότι δεν υπάρχει .NET SDK εγκατεστημένο στο σύστημά σας.

## Λύση: Εγκατάσταση .NET 8.0 SDK

### Βήμα 1: Κατεβάστε το .NET SDK

1. Πηγαίνετε στη σελίδα: **https://dotnet.microsoft.com/download/dotnet/8.0**
2. Κάντε click στο **"Download .NET SDK x64"** (για Windows 64-bit)
   - Το SDK περιλαμβάνει και το runtime, οπότε χρειάζεστε μόνο το SDK

### Βήμα 2: Εγκατάσταση

1. Τρέξτε το installer που κατεβάσατε (`dotnet-sdk-8.0.xxx-win-x64.exe`)
2. Ακολουθήστε τα βήματα του installer (Next, Next, Install)
3. Περιμένετε να ολοκληρωθεί η εγκατάσταση

### Βήμα 3: Επαναφορά Terminal

**ΣΗΜΑΝΤΙΚΟ:** Κλείστε και ανοίξτε ξανά το PowerShell/Terminal μετά την εγκατάσταση!

Αυτό είναι απαραίτητο για να αναγνωριστεί το .NET SDK.

### Βήμα 4: Επαλήθευση

Ανοίξτε ένα **νέο** PowerShell window και εκτελέστε:

```powershell
dotnet --version
```

Θα πρέπει να δείτε κάτι σαν: `8.0.xxx`

### Βήμα 5: Τρέξτε το Project

Μετά την επιτυχή εγκατάσταση, επιστρέψτε στο project folder και εκτελέστε:

```powershell
dotnet restore Kronos.slnx
dotnet build Kronos.slnx
dotnet run --project Kronos.csproj
```

---

## Εναλλακτική: Visual Studio Installer

Αν έχετε ήδη Visual Studio:

1. Ανοίξτε το **Visual Studio Installer**
2. Κάντε click στο **"Modify"** δίπλα στο Visual Studio
3. Στο tab **"Individual components"**, αναζητήστε **".NET 8.0 SDK"**
4. Επιλέξτε το και κάντε **"Modify"**

---

## Αν συνεχίζει να μην λειτουργεί

1. **Restart τον υπολογιστή** - μερικές φορές χρειάζεται restart
2. Ελέγξτε το PATH: 
   ```powershell
   $env:PATH -split ';' | Select-String dotnet
   ```
   Θα πρέπει να βλέπετε κάτι σαν: `C:\Program Files\dotnet\`

3. Αν δεν υπάρχει, προσθέστε το manually στο PATH:
   - Windows Settings → System → About → Advanced system settings
   - Environment Variables → System Variables → Path → Edit
   - Προσθέστε: `C:\Program Files\dotnet`

---

## Direct Download Link

**Windows x64 SDK:**
https://dotnet.microsoft.com/download/dotnet/thank-you/sdk-8.0.404-windows-x64-installer

---

## Μετά την Εγκατάσταση

Όταν ολοκληρωθεί η εγκατάσταση, μπορείτε να χρησιμοποιήσετε το `run.bat` ή `run.ps1` script που δημιουργήσαμε, ή να τρέξετε manual:

```powershell
cd "D:\xampp\htdocs\TaxSystem Clone"
dotnet restore
dotnet build
dotnet run
```

