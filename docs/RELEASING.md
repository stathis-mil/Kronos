# Kronos — Έκδοση & auto-update (Velopack)

## 1) Semantic versioning

Η κεντρική έκδοση ορίζεται στο `Directory.Build.props` (`<Version>`) και παραλληλίζει με **git tag** `v1.0.0`.

## 2) Build publish (Windows x64, self-contained)

```powershell
dotnet publish "Kronos.csproj" -c Release -r win-x64 --self-contained true -o publish/win-x64
```

## 3) Package με Velopack (CLI)

```powershell
dotnet tool install --global vpk
vpk pack -u Kronos -v 1.0.0 -p publish/win-x64 -o Releases
```

Τα αρχεία (`RELEASES`, `*.nupkg`, `*Setup*.exe` αν παράγονται) ανεβαίνουν σε **ένα σημείο** που βλέπει το public HTTPS.

## 4) Static feed (SimpleWebSource)

Η `Update.FeedUrl` στο `appsettings.json` (ή user override) πρέπει να δείχνει στο **βασικό URL** από το οποίο εξυπηρετείται το `RELEASES` (Velopack κάνει GET `{baseUrl}/RELEASES`).

Ένα τυπικό σενάριο: ανέβασμα του φακέλου `Releases` σε:

- **Azure Blob** / **S3** / **Nginx** / **Cloudflare R2** με public HTTPS, π.χ. `https://cdn.example.com/kronos/`
- Ή **GitHub Pages** static site με το `Releases` folder ως `wwwroot`

Παράδειγμα ρύθμισης (όχι πραγματικό URL):

```json
"Update": {
  "FeedUrl": "https://cdn.example.com/kronos-updates/"
}
```

## 5) GitHub Releases (GithubSource)

Αντί για static feed, μπορείς να αφήσεις κενό το `FeedUrl` και να ορίσεις:

```json
"Update": {
  "FeedUrl": null,
  "GithubRepoUrl": "https://github.com/ORG/REPO",
  "GithubAccessToken": "ghp_…",
  "GithubIncludePrerelease": false
}
```

- Για private repo απαιτείται **token** με δικαιώματα `repo` (ή scope που επιτρέπει releases).
- Για public repo το token μπορεί να μείνει κενό (χαμηλό rate limit χωρίς auth).

Η `vpk` εξακολουθεί να παράγει τα `Releases`· τα ανεβάζεις ως **GitHub Release assets** (το CI `release` job στο `.github/workflows/ci.yml` ακολουθεί αυτή τη ροή).

## 6) Product analytics (opt-in)

Το `ProductAnalytics.Enabled` (default: `false`) στέλνει ένα anonymized JSON POST (έκδοση + σταθερό `i` per machine, χωρίς email/username) στο `EndpointUrl` σου — χρήσιμο για adoption counters με δικό σου API.

## 7) E2E (FlaUI)

Το `tests/Kronos.E2E` ξεκινά το `Kronos.exe` με `KRONOS_DATA_ROOT` + `KRONOS_E2E=1` (ίδια seed DB λογική με τα integration tests).

```powershell
dotnet build Kronos.slnx -c Release
$env:BUILD_CONFIGURATION = "Release"
dotnet test tests/Kronos.E2E/Kronos.E2E.csproj -c Release --no-build
```

Ή ορίστε `KRONOS_E2E_EXE` στο πλήρες path του εκτελέσιμου.

## 8) CI

Στο `push` tag `v*.*.*`, το `ci.yml` παίρνει `dotnet publish` + `vpk pack` + (προαιρετικά) Inno Setup. Ξεχωριστό job `e2e-ui` (μετά τα unit) τρέχει το FlaUI smoke.

Βλ. επίσης `docs/CODE_SIGNING.md` για **υπογραφή** του `.exe` / installer.
