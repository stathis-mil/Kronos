# Kronos Desktop (Electron) — GitHub Release



## Προαπαιτούμενα



- Git repository συνδεδεμένο με GitHub (`git remote add origin …`).

- Workflow **Desktop Electron NSIS** (`.github/workflows/desktop-electron-dist.yml`).

- Έκδοση semver στο `desktop/package.json`.



## Πρώτη φορά (git)



```powershell

cd "c:\laragon\www\TaxSystem Clone"

git init

git add .

git commit -m "chore: initial commit"

git branch -M main

git remote add origin https://github.com/stathis-mil/Kronos.git

git push -u origin main

```



## Τοπική δοκιμή updater (generic feed)



```powershell

cd desktop

npm run dist:updates              # παλιά έκδοση → εγκατάσταση Setup *.exe

npm run dist:updates -- 0.1.2     # νεότερη στο feed

npm run updates:serve             # terminal 1

npm run e2e:update:preflight

.\scripts\launch-kronos-with-feed.ps1 -NoServe

```



Μετά login: **Έλεγχος ενημερώσεων** → λήψη → επανεκκίνηση. Logs: `%APPDATA%\Kronos\logs\main.log`.



## Τοπικό build με GitHub metadata (όπως CI)



```powershell

cd desktop

$env:KRONOS_GITHUB_REPO = "stathis-mil/Kronos"

npm run dist:github

npm run verify:update-artifacts

```



Δημιουργεί `app-update.yml` που δείχνει στις **GitHub Releases** του repo (χωρίς upload — `publish never`).



## Production release (tag)



```powershell

cd desktop

npm run release:preflight

# Ενημερώστε build/release-notes.md αν χρειάζεται

cd ..

git add desktop/package.json desktop/build/release-notes.md

git commit -m "chore(desktop): release 0.1.1"

.\desktop\scripts\release-tag.ps1 -Version 0.1.1

git push origin main

git push origin electron-v0.1.1

```



Ή με push tag σε ένα βήμα: `.\desktop\scripts\release-tag.ps1 -Push` (αφού υπάρχει remote).



Το tag **`electron-v*`** (όχι `v*`) ενεργοποιεί `--publish always` και ανεβάζει NSIS + `latest.yml` στο GitHub Release.



## Χωρίς tag (μόνο artifacts)



Actions → **Desktop Electron NSIS** → **Run workflow** (`workflow_dispatch`): NSIS χωρίς Release· λήψη `.exe` / `latest.yml` από artifacts του run.


