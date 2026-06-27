# Kronos Desktop (Electron + TypeScript + React + SQLite)

Offline-first desktop stack, ξεχωριστό από το υπάρχον WPF project στο repo root.

## Stack

| Στρώμα            | Επιλογή                                                                                     |
| ----------------- | ------------------------------------------------------------------------------------------- |
| UI                | **React 19** + **Next.js 15** (App Router), `output: 'export'` → `web/out/`                 |
| Shell             | **Electron 33** (tray, shortcuts, notifications, IPC)                                       |
| DB                | **SQLite** via **better-sqlite3** (WAL, FK ON), migrations SQL σε `electron/db/migrations/` |
| Επικοινωνία UI↔DB | **IPC** κλήσεις μόνο μέσω `preload` + `contextBridge` — τύποι στο `shared/ipc.ts`           |

## Απαιτήσεις

- Node.js ≥ 20
- Windows (δοκιμένο NSIS μέσω electron-builder)· το `better-sqlite3` επανασυντίθεται στο `postinstall` για το ABI του Electron.

## Εγκατάσταση

```powershell
cd desktop
npm install
```

## Ποιότητα κώδικα (τοπικά / CI)

```powershell
npm run ci
```

Εκτελεί `lint` (ESLint), `format:check` (Prettier), `typecheck`, `test` (Vitest: `shared/**/*.test.ts` και `web/app/lib/**/*.test.ts`), πλήρη `build` και **`electron-builder --dir`** (αποσυμπιεσμένο `win-unpacked` κάτω από `dist/installer/`) ώστε το CI να επιβεβαιώνει ότι το packaging (asar, `better-sqlite3`) ολοκληρώνεται — χωρίς πλήρες NSIS installer.

## Development

Το `npm run dev` ρυθμίζει **`PORT=3000`** ώστε το Next και το Electron να στοχεύουν την **ίδια** θύρα (αν η 3000 είναι κατειλημμένη, το Next μπορεί να πάει αλλού — κλείσε ό,τι την κρατά ή όρισε άλλο `PORT` στο script `dev` του `package.json`). Το Electron περιμένει το `tcp` με `cross-env-shell wait-on tcp:$PORT`.

```powershell
npm run dev
```

Αν προτιμάς χειροκίνητα στο `desktop/` μόνο Next, εκεί εξακολουθεί να ισχύει το προεπιλεγμένο `3000`, εκτός αν έχεις `PORT` στο περιβάλλον.

**Σημαίνουν συνήθως λίγα:** τα `Unable to move the cache` σε dev είναι συχνό lock αντιζηλίας/AV· με ξεχωριστό `disk-cache` ανά διεργασία στην dev λειτουργία τα μειώνουμε· αν μένουν, το κλείσιμο διπλής εκκίνησης ή εξαίρεση AV βοηθά.

Το **`Global shortcut … not registered`** σημαίνει ότι κάτι άλλο κράτησε το `Ctrl+Shift+K`.

### Αν λείπει το `window.kronos` (IPC / login)

Μη φορτώνεις το Next **μόνο** σε Chrome/Edge· χρειάζεσαι το παράθυρο **Electron** από `npm run dev`. Μετά το `tsc`, το **`npm run compile:electron`** τρέχει **`bundle:preload`** (esbuild): το `preload.js` γίνεται **ένα κοινωνικό αρχείο**, ώστε σε **packaged παραγωγή** με **`sandbox: true`** να μη λείπει το bridge. Σε **ανάπτυξη** παραμένει **`sandbox: false`** για λιγότερη τριβή με DevTools. Για σφάλμα preload δες `electron-log` ή **`[kronos] preload-error`** στο stderr του main· για regression το **`verify:preload`** αποτυγχάνει αν ξανά γίνεται `require` σε `shared/ipc` από χωρίς bundle preload.

### Γιατί η βάση «είναι άδεια» και μετάβαση από την παλιά εφαρμογή

Το `kronos-desktop` κρατά **δικό του αρχείο SQLite** μέσα στο Electron **userData** (παράλληλα με τα exports του WPF)· στην πρώτη εκκίνηση τρέχουν migrations και (αν δεν υπάρχουν χρήστες) προστίθεται μόνο ο default `admin`. Δεν επαναχρησιμοποιεί αυτόματα το **`%LOCALAPPDATA%\Kronos\Data\taxsystem.db`** του παλιού Kronos/WPF — μεταφορά γίνεται **επιλέγοντας backup**.

Προτιμώμενος δρόμος: στην **έκδοση WPF** να κάνεις **εξαγωγή πλήρους ZIP** (περιλαμβάνει `taxsystem.db` στην κορυφή του ZIP + φάκελο `Documents/`). Μετά, στο Electron (μενού **Αρχείο** ή tray): **«Επαναφορά από πλήρες ZIP…»**. Ο κώδικας αναζητά **`taxsystem.db` ή `kronos.db`** στο αρχείο· αντικαθιστά την τοπική βάση και αντιγράφει τα έγραφα που ταιριάζουν (και επανασυντονίζει τα `FilePath` όπου χρειάζεται).

Η εισαγωγή snapshot JSON/ZIP που βλέπεις για **έναν πελάτη** είναι άλλη ροή· το **ολόκληρο σύστημα** από WPF περνάει από **πλήρες ZIP**, όχι από το ένα-ενός πελάτη.

Αν έχεις μόνο αρχείο **`taxsystem.db`** χωρίς ZIP (και χωρίς έγγραφα ή με χειροκίνητα paths), μπορείς εντεχνικά με **κλειστή την εφαρμογή** να το αντιγράψεις πάνω στο `kronos.db` που δείχνει η εφαρμογή (`SystemGetPaths` / status DB)· η επόμενη εκκίνηση θα εφαρμόσει migrations και θα προσαρμόσει τυχόν παλαιότερο πίνακα `Users`.

Από τη γραμμή εντολών (Windows, **κλείσε πρώτα** το Kronos Desktop αν τρέχει· αλλιώς η βάση μένει κλειδωμένη):

```powershell
cd desktop
npm run import:wpf:dry-run
npm run import:wpf
```

Το **`import:wpf`** περνάει **`--force-wipe`**: διαγράφει όλους τους πελάτες / υποχρεώσεις / έγγραφα της **τρέχουσας** Electron βάσης και τα αντικαθιστά με δεδομένα από `%LOCALAPPDATA%\Kronos\Data\taxsystem.db` (ή `TaxSystemClone` αν δεν υπάρχει το Kronos) και αντιγράφει αρχεία από το αντίστοιχο φάκελο **`Documents`**. Οι πίνακες **Users** / **AuditLogs** διατηρούνται.

Για τα **`import:wpf`** και **`import:tax-folder*`**, ο προεπιλεγμένος στόχος (`--dest-db`, `--dest-docs`) είναι **`app.getPath('userData')`** (π.χ. `…/data/kronos.db` και `…/documents`) — ίδιο μοτίβο με την τρέχουσα εγκατάσταση· χρησιμοποιήστε ρητά flags για άλλη διαδρομή.

**Όνομα εφαρμογής / `userData`:** Ο τίτλος της εφαρμογής ορίζεται σε **`Kronos`** (`electron-builder` **`productName`** και ρητά **`app.setName('Kronos')`** στην εκκίνηση του main και των CLI scripts)· το `userData` ευθυγραμμίζεται με το εγκατεστημένο NSIS installer (σε Windows συνήθως `%APPDATA%\Kronos`). Αν έχετε παλαιά δεδομένα ανάπτυξης κάτω από **`Roaming/kronos-desktop`**, αντιγράψτε χειροκίνητα `data/kronos.db` και τον φάκελο **`documents`** στον τωρινό φάκελο **`Kronos`** αν χρειάζεται.

### Φάκελος SQL Tax (`dbo.*.Table.sql`)

Αν έχετε εξάγει τα δεδομένα από το MSSMS ως αρχεία **SQL** (συνήθως **Unicode UTF-16**, υποστηρίζεται)· ο κώδικας είναι το **`mergeTaxExportSqlFolder`** (ίδια λογική με **Πελάτες → Εισαγωγή από Tax (φάκελος SQL)**).

Από την κονσόλα (**κλείστε το Kronos Desktop** αν γράφετε στην προεπιλεγμένη τοπική βάση, ώστε να μην κλειδώνει το WAL):

```powershell
cd desktop
npm run import:tax-folder:dry-run -- --tax-folder "C:\Διαδρομή\Tax"
npm run import:tax-folder -- --tax-folder "C:\Διαδρομή\Tax"
```

Το script **`import:tax-folder`** στο `package.json` περνά **`--confirm-wipe`**. Προαιρετικά **`--dest-db`** / **`--dest-docs`** αν δεν θέλετε τις προεπιλογές που βασίζονται στο **`userData`** (βλ. παραπάνω). Προαιρετικά **`--progress`** εκτυπώνει τις φάσεις ανάγνωσης / εγγραφής στο **stderr**.

## Παραγωγή (static UI + Electron)

```powershell
npm run build
npm run dist
```

Το installer (NSIS x64) βγαίνει στο `desktop/dist/installer/` (αρχείο \*.exe ανά έκδοση/configuration).

### Έλεγχος μετά το packaged build (smoke)

Πριν το NSIS, τοπικά ή στο CI, το **`npm run compile:electron`** επιβεβαιώνει ότι το **`dist-electron/electron/preload.js`** είναι bundle (όχι loose `require` σε `shared/ipc`). Αν ελέγχετε χωρίς installer, τρέξτε **`npm run electron:pack-dir`** (μετά `npm run build`) και ανοίξτε το `dist/installer/win-unpacked/Kronos.exe`.

Μετά το `npm run dist` και εγκατάσταση του NSIS:

1. Σύνδεση ως **`admin`** (αρχικός λογαριασμός).
2. **Πελάτες** → ενότητα πυλών → **Εμφάνιση κωδικών** · κουμπί **Αντιγραφή** δίπλα σε χρήστη / κωδικό.
3. Πίνακας **Λογαριασμοί χρηστών** (ορατός μόνο σε **admin**): δημιουργία δοκιμαστικού χρήστη, επαναφορά κωδικού, διαγραφή (με περιορισμούς).
4. Εναλλακτικά: **Εξαγωγή / προεπισκόπηση πλήρους ZIP** για να επιβεβαιώσετε ότι οι διαδρομές βάσης/εγγράφων αντιστοιχούν στο `%AppData%\Kronos` όπως στην ημερήσια χρήση.

Μετά την εγκατάσταση, το κύριο παράθυρο **εμφανίζεται αυτόματα** μόλις φορτωθεί η UI (`ready-to-show`). Εάν εξακολουθεί να μην φαίνεται τίποτα, δες αν η εξάρχειας εξέδοση ήταν πριν από αυτή την αλλαγή· χτίσε ξανά το installer με `npm run dist`. Το εικονίδιο **Kronos** μπορεί να εμφανίζεται στη **γραμμή συστήματος** (tray· ίσως κρύβεται στη «συλλογή κρυφών εικονιδίων»)· δεξί κλικ: εισαγωγή snapshot πελάτη, εξαγωγή / προεπισκόπηση / επαναφορά πλήρους ZIP, έξοδος· ή με **Ctrl+Shift+K** εμφανίζεται το παράθυρο.

## Packaging χωρίς υπογραφή (Windows)

Για ανάπτυξη, στο `electron-builder.yml` είναι απενεργοποιημένο το `signAndEditExecutable`, ώστε να μην κατεβαίνει/εξάγεται το `winCodeSign` archive (σε ορισμένα setups τα symlinks μέσα στο archive αποτυγχάνουν χωρίς **Developer Mode** ή ανεβασμένο shell). Ο job **Desktop (Electron + UI)** στο GitHub Actions τρέχει **`electron-builder --dir`** ως μέρος του `npm run ci` (μετά το build), ώστε να επαληθεύεται το packaging χωρίς πλήρες NSIS. Για επίσημο code signing, ρυθμίστε τα credentials που απαιτεί η electron-builder (π.χ. secrets στο CI).

**Εικονίδιο:** `desktop/build/icon.png` — installer NSIS, taskbar, tray και ειδοποιήσεις (`appId: io.kronos.desktop`). Αντικαταστήστε το PNG για rebrand· στο packaged app διατίθεται ως `resources/icon.png`.

Ο πλήρης **`npm run dist`** τοπικά τρέχει το NSIS χωρίς δημοσίευση. Στο **`electron-builder.yml`** είναι **`publish: ~`** ώστε τα τοπικά builds να μην απαιτούν `repository` στο `package.json` (αποφεύγεται crash του electron-builder). Το packaged app από τοπικό `dist` **δεν** ενεργοποιεί αυτόματα feed ενημέρωσης — για δοκιμή updater χρησιμοποιήστε build από το workflow **Desktop Electron NSIS** ή ορίστε **`KRONOS_UPDATE_BASE_URL`**.

Το workflow **`Desktop Electron NSIS`** τρέχει με δύο τρόπους:

- **Actions → Run workflow** (`workflow_dispatch`): NSIS **`--publish never`**· ανεβαίνουν artifacts στο run (`*.exe`, `latest.yml`, `*.blockmap`) για λήψη ή mirror χωρίς GitHub Release.
- Με **push ετικέτας** `electron-vX.Y.Z` όπως `electron-v0.1.5` (semver με **ακριβώς** τρία τμήματα) εκτελείται **`--publish always`**: ενημερώνεται ή δημιουργείται **GitHub Release** μέσω `GH_TOKEN`. Περνάμε `-c.extraMetadata.version=X.Y.Z` ώστε η έκδοση του installer να ταιριάζει στην ετικέτα **χωρίς να αλλάζετε υποχρεωτικά** **`package.json`**.

Οι ετικέτες **`v*`** σχετίζονται με τις υπάρχουσες ροές dotnet/WPF. Για τις διανομές NSIS Electron κρατάτε **`electron-v*`** ως ξεχωριστό πρόθημα ώστε να μειώνεται ο κίνδυνος ανεπιθύμητων παράλληλων εκτελέσεων workflow λόγω παρόμοιου προτύπου tag.

### Auto-update μέσω GitHub ή static URL

Σε **packaged** build που περιέχει **`app-update.yml`** (π.χ. από το workflow **Desktop Electron NSIS**), το **`electron-updater`** **χωρίς** **`KRONOS_UPDATE_BASE_URL`** ρωτά τις **GitHub Releases** του repo. Με **`KRONOS_UPDATE_BASE_URL`** το feed γίνεται **generic HTTP** προς **`latest.yml`** (CDN, εσωτερικός mirror κ.λπ.).

- **`autoDownload = false`** — δεν ξεκινά λήψη χωρίς ενέργεια χρήστη.
- **Έλεγχος μετά login** — μία φορά ανά «συνεδρία σύνδεσης» (μέχρι logout)· αν υπάρχει νεότερη έκδοση, **ειδοποίηση Windows** και highlight στο **`UpdatesControls`** (χωρίς αυτόματη λήψη).
- **Χωρίς έλεγχο στην εκκίνηση app** πριν το login.
- **UI (μετά login)**: στη γραμμή εργαλείων, **`UpdatesControls`** — έλεγχος, λήψη, επανεκκίνηση με εγκατάσταση, πρόοδος λήψης (IPC `kronos:updates:*`). Αν ο updater δεν είναι ενεργός (π.χ. τοπικό `npm run dist` χωρίς feed), εμφανίζεται συνοπτικό μήνυμα αντί για κουμπιά.
- **Μενού Βοήθεια → Έλεγχος για ενημερώσεις…** — ίδια ροή με native διαλόγους (ενεργό μόνο σε packaged, όχι dev).
- **Tray (δεξί κλικ)** — ίδιος έλεγχος ενημερώσεων.

**Δοκιμή τοπικά (generic feed):** ανεβάστε `latest.yml` + installer σε static URL, εγκαταστήστε παλιότερη έκδοση, ορίστε **`KRONOS_UPDATE_BASE_URL`** στο περιβάλλον πριν ανοίξετε την εφαρμογή, μετά **Έλεγχος ενημερώσεων** από UI ή μενού.

#### Δοκιμή end-to-end στο Windows (δύο εκδόσεις, χωρίς GitHub)

Από το `desktop/` (ή `npm run …` από τη ρίζα repo):

1. **Παλιά έκδοση** — `npm run dist:updates` (χρησιμοποιεί την έκδοση του `package.json`, π.χ. `0.1.0`)· εγκαταστήστε το `dist/installer/Kronos Setup *.exe`.
2. **Νεότερη έκδοση** — `npm run dist:updates -- 0.1.1` (δημιουργεί installer `0.1.1` + `latest.yml` που δείχνει στο `http://127.0.0.1:8765/`).
3. **Feed server** — σε δεύτερο terminal: `npm run updates:serve` (σερβίρει `dist/installer/`).
4. **Έλεγχος** — ανοίξτε την εγκατεστημένη παλαιότερη έκδοση· **Έλεγχος ενημερώσεων** → λήψη → επανεκκίνηση.

**Preflight:** `npm run e2e:update:preflight` (feed HTTP + εγκατεστημένο exe + artifact στον δίσκο).

Το `dist:updates` περνά **`publish.provider=generic`** και **`publish.url=http://127.0.0.1:8765/`** (override με **`KRONOS_UPDATE_FEED_URL`** κατά το build). Το `updates:serve` δέχεται port/φάκελο ως ορίσματα: `npm run updates:serve -- 9000`.

Αν το build **δεν** περιέχει `app-update.yml` (απλό `npm run dist`), ορίστε πριν την εκκίνηση **`KRONOS_UPDATE_BASE_URL=http://127.0.0.1:8765/`**.

**Γρήγορη εκκίνηση (Windows):** μετά το `dist:updates` και εγκατάσταση παλιάς έκδοσης, από `desktop/`:

```powershell
.\scripts\launch-kronos-with-feed.ps1
```

Ξεκινά το feed server (αν δεν περάσετε `-NoServe`) και ανοίγει το εγκατεστημένο Kronos με **`KRONOS_UPDATE_BASE_URL`**.

**Επαλήθευση artifacts:** το `dist:updates` τρέχει αυτόματα `verify:update-artifacts` (semver στο `latest.yml`, ώστε το `.exe` να υπάρχει). Χειροκίνητα: `npm run verify:update-artifacts`. Το workflow **Desktop Electron NSIS** κάνει τον ίδιο έλεγχο μετά το build.

**Logs:** τα συμβάντα updater (`checking`, `update-available`, `error`, `update-downloaded`) γράφονται στο **`electron-log`** (`KRONOS_DEBUG_LOG=1` για verbose).

**Σημειώσεις έκδοσης:** επεξεργαστείτε `desktop/build/release-notes.md` πριν από tag ή `dist:updates`· το περιεχόμενο μπαίνει στο `latest.yml` / GitHub Release (μέσω `releaseInfo` στο `electron-builder.yml`).

#### Δημοσίευση στο GitHub (production)

1. **`npm run bump:version -- minor`** (ή `patch` / `major` / `0.1.2`) — ενημέρωση `package.json`.
2. **`npm run release:preflight`** (ή `npm run release:preflight -- 0.1.2` για έλεγχο έκδοσης tag).
3. Ενημερώστε `build/release-notes.md`.
4. Δημιουργήστε και push tag **`electron-vX.Y.Z`** (semver τριών τμημάτων).
5. Το workflow **Desktop Electron NSIS** χτίζει NSIS (με shortcuts Επιφάνεια εργασίας / Μενού Έναρξης), `latest.yml`, `app-update.yml` και δημοσιεύει **GitHub Release** (`--publish always`).
6. Οι χρήστες με εγκατεστημένη έκδοση λαμβάνουν hint μετά login ή ελέγχουν χειροκίνητα.

Λεπτομέρειες: [`docs/ELECTRON-RELEASE.md`](../docs/ELECTRON-RELEASE.md).

**Επαλήθευση packaging:** `npm run verify:packaged-app` (μετά `pack` / `dist`)· `npm run verify:update-artifacts` (μετά `dist:updates`).

## Σημειώσεις

- Σύνδεση προεπιλεγμένα **`admin` / `admin123`** με `MustChangePassword=1` (εκτός `KRONOS_E2E=1`).
- **Πελάτες** (CRUD), **υποχρεώσεις** ανά εστιασμένο πελάτη, **έγγραφα**, **προσεχείς υποχρεώσεις** με audit — ίδιες λειτουργίες στο μενού **Αρχείο** και στο **συρτάρι (tray)**: εισαγωγή snapshot πελάτη· εξαγωγή πλήρους ZIP· προεπισκόπηση ZIP (διάλογος ή IPC στο panel)· επαναφορά από πλήρες ZIP· εισαγωγή **φακέλου Tax SQL** (μοτίβο dbo.\*.Table.sql).
- **Πλήρες ZIP backup**: υπόμνημα SQLite μέσω `backup()` συν διαχειριζόμενα αρχεία κάτω από «Documents», `metadata.json` (έκδοση εφαρμογής, πλήθη πινάκων, hostname κ.λπ.). Προεντολισμένο path αποθήκευσης: `Documents/Kronos Backups/<hostname>/`. Υποστηρίζεται επαναφορά από εξαγμένο ZIP ή από παλιό σχετικό ZIP WPF αν υπάρχει `taxsystem.db` σε συμβατό σχήμα. **Προεπισκόπηση ZIP** (IPC χωρίς να αλλάζουν τοπικά δεδομένα) πριν την επαναφορά. Μετά επιτυχή εξαγωγή πλήρους ZIP εμφανίζεται **ειδοποίηση Windows** (αν επιτρέπουν οι ρυθμίσεις ειδοποιήσεις για την εφαρμογή).
- **Snapshot πελάτη**: εξαγωγή JSON ή ZIP και εισαγωγή (με audit)· οι γραμμές `client` περιλαμβάνουν και πεδία πυλών όταν έχουν καταχωρηθεί.
- **Εισαγωγή legacy Tax (SQL)**: από το UI (**Πελάτες** / μενού / tray — με **πρόοδο** και χωριστό **dry-run μόνο προεπισκόπησης**) ή CLI `npm run import:tax-folder*` (προαιρετικά `--progress`).
- Το Electron σε production φορτώνει `web/out/index.html`· **δεν** τρέχει SSR μέσω Next στην φόρτιση σε παραγωγικό build.
- **Παράθυρο κύριου παραθύρου**: αποθηκεύονται μέγεθος, θέση και αν ήταν μεγιστοποιημένο στο `%APPDATA%/<app>/window-state.json` (ή αντίστοιχο userData ανά λειτουργικό). Αν η αποθηκευμένη θέση δεν τέμνει καμία οθόνη (π.χ. αποσυνδέθηκε μονήτορας), επανακεντράρεται στην κύρια οθόνη.
- **Ασφάλεια / IPC**: σχήματα **Zod** στο `shared/ipc-schemas.ts`· τα περισσότερα κανάλια χρειάζονται ενεργή σύνδεση· αλλαγή κωδικού μόνο αν το όνομα χρήστη ταιριάζει με τη συνεδρία. Οι εντολές **διαχείρισης λογαριασμών** (`users:list` / δημιουργία / διαγραφή / επαναφορά κωδικού) επιτρέπονται μόνο για χρήστες με ρόλο **`admin`**. Το μενού / tray που ανοίγει backup ή snapshot επίσης αποκλείεται χωρίς login.
- **CSP (παραγωγή `file:`)**: `Content-Security-Policy` μέσω `session.defaultSession.webRequest`. Το Next static export βάζει **inline scripts** για το hydration· το `script-src` πρέπει να επιτρέπει `'unsafe-inline'` αλλιώς η διεπαφή μένει κενή ή σπασμένη.
- **Sandbox renderer**: σε **packaged** build **`sandbox: true`**· το preload **bundle-εται** (`esbuild` μετά το `tsc`). Σε **dev** **`sandbox: false`** ώστε να αποφεύγονται edge cases με DevTools.
- **Καταγραφή (`electron-log`)**: `KRONOS_DEBUG_LOG=1` ή `DEBUG=kronos` για verbose· προαιρετική αντανάκλαση στην κονσόλα με `KRONOS_MIRROR_LOG_TO_CONSOLE=1`.
- **Αναβαθμίσεις**: χωρίς **`KRONOS_UPDATE_BASE_URL`** το **electron-updater** ρωτά τις **GitHub Releases** σύμφωνα με **`app-update.yml`**. Με ρητά **`KRONOS_UPDATE_BASE_URL`** το feed είναι **generic HTTP** προς το **`latest.yml`** (CDN κ.ά.) αντί για το API των Releases. Και στις δύο ρυθμίσεις **`autoDownload` μένει απενεργοποιημένο**.
- **i18n στο web**: κάθε γλώσσα συγχωνεύεται από `locales/<el|en>/core.json` (login, toolbar, σύστημα κ.λπ.) και `panels.json` (πίνακες/backup)· το `deepMerge` στο `web/app/lib/i18n.ts` δίνει το namespace `common`· η γλώσσα UI αποθηκεύεται στο `localStorage` (`kronos_locale`).
