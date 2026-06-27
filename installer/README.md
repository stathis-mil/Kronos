# Kronos — Installer

Δύο εναλλακτικοί τρόποι διανομής:

## 1. Velopack (προτεινόμενος για auto-update)

Το Velopack είναι το default για εγκαταστάσεις που θέλουν να λαμβάνουν updates αυτόματα:

```powershell
dotnet publish "Kronos.csproj" -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet tool install --global vpk
vpk pack -u Kronos -v 1.0.0 -p publish/win-x64 -o Releases
```

Ανέβασε τα `Releases/*` σε GitHub Releases ή σε ιδιωτικό CDN και ρύθμισε το
`appsettings.json → Update.FeedUrl`. Το CI pipeline κάνει αυτόματο packaging
όταν γίνει push tag της μορφής `v*.*.*`.

## 2. Inno Setup (classic installer χωρίς auto-update)

Κατάλληλο για on-prem deployments χωρίς network access:

```powershell
# 1) Build & publish
dotnet publish "Kronos.csproj" -c Release -r win-x64 --self-contained true -o publish/win-x64

# 2) Compile installer (απαιτεί Inno Setup 6: https://jrsoftware.org/isdl.php)
iscc /DMyAppVersion=1.0.0 installer/Kronos.iss
```

Το .exe installer παράγεται στον φάκελο `dist/installer/`.

### Παράμετροι
- `/DMyAppVersion=X.Y.Z` — ορίζει την έκδοση που εμφανίζεται στον installer.
- `/DSourceDir=path\to\publish` — override του source folder.

### Σε CI
Το job `installer` στο `.github/workflows/ci.yml` (σε tag `v*.*.*`) εκδίδει αυτόματα
το `Kronos-Setup-{version}.exe` με Inno Setup 6.
