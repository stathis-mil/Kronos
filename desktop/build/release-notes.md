# Kronos Desktop 0.1.1

## Νέα

- Πλήρης ροή **auto-update** (electron-updater): έλεγχος μετά login, λήψη, επανεκκίνηση.
- UI **UpdatesControls** στη γραμμή εργαλείων + μενού Βοήθεια / tray.
- Διαγνωστικά: κατάσταση updater, διαδρομή **electron-log**.
- Scripts: `dist:updates`, `updates:serve`, `e2e:update:preflight`, `bump:version`, `release:preflight`.

## Εγκατάσταση

1. Κλείστε πλήρως την τρέχουσα εφαρμογή Kronos.
2. Εκτελέστε το NSIS installer από GitHub Releases.
3. Οι ενημερώσεις ελέγχονται αυτόματα μία φορά μετά login ή χειροκίνητα από UI / Βοήθεια.
