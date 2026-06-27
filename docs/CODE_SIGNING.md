# Code signing (Windows) — Kronos

Η **υπογραφή** μειώνει SmartScreen warnings. Απαιτεί **PIV/EV certificate** (π.χ. DigiCert, Sectigo) — δεν αποστέλλεται εδώ.

## 1) Αρχεία προς υπογραφή

- Το WPF `Kronos.exe` (μετά το `dotnet publish`)
- Ή το τελικό output του Inno Setup (`Kronos-Setup-*.exe`)

Μπορείς να υπογράφεις **μόνο** το setup installer, ή και το `Kronos.exe` πριν το `vpk pack` — εξαρτάται από την policy σου.

## 2) signtool (locally / CI)

Κλασική κλήση (timestamp):

```bat
signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td sha256 /f C:\certs\kronos.pfx /p "*****" C:\out\Kronos.exe
```

- Προστατεύετε το PFX/κωδικό: σε CI, χρησιμοποιήστε **GitHub Encrypted Secret** (base64 του PFX) και γράψτε bytes σε file σε encrypted runner step.

## 3) Inno Setup

Με εγκατεστημένο το [Windows SDK]:

```iss
; Παράδειγμα — προσαρμόστε paths / sign parameters
; [Setup]
; SignTool=signtool $f
```

Η έτοιμη αποσφαλμάτωση του ISCC: `/Ssigntool=...` (δείτε [Inno Setup: SignTool](https://jrsoftware.org/ishelp/topic_setupsigntool.htm)).

## 4) Script

Δείτε `tools/sign-exe.ps1` — no-op script που καλεί `signtool` μόνο αν `KRONOS_SIGN_PFX` / `KRONOS_SIGN_PASS` (ή params) δίνονται, ώστε τα CI/τοπικά builds **χωρίς cert** να μην σπάνε.

## 5) CI (GitHub Actions)

- Πρόσθεσε **Repository secrets**: π.χ. `WINDOWS_PFX_BASE64`, `WINDOWS_PFX_PASS`.
- Έχουμε παραλείψει αυτόματη υπογραφή στο public template — κάθε org έχει διαφορετικό CA.
