# Δημιουργία tag electron-vX.Y.Z για GitHub Release workflow.
# Χρήση (από desktop/):
#   .\scripts\release-tag.ps1
#   .\scripts\release-tag.ps1 -Version 0.1.1 -Push

param(
  [string]$Version = "",
  [string]$Remote = "origin",
  [switch]$Push,
  [switch]$SkipPreflight
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$desktopDir = Split-Path -Parent $scriptDir
$repoRoot = Split-Path -Parent $desktopDir

if (-not $Version) {
  $pkg = Get-Content (Join-Path $desktopDir "package.json") -Raw | ConvertFrom-Json
  $Version = $pkg.version
}

$tag = "electron-v$Version"

Push-Location $repoRoot
try {
  if (-not (Test-Path ".git")) {
    Write-Error "Δεν υπάρχει git repo. Τρέξτε πρώτα: git init && git remote add origin <url>"
  }

  if (-not $SkipPreflight) {
    Push-Location $desktopDir
    npm run release:preflight -- $Version
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Pop-Location
  }

  $existing = git tag -l $tag 2>$null
  if ($existing) {
    Write-Error "Το tag $tag υπάρχει ήδη. Χρησιμοποιήστε νέα έκδοση (npm run bump:version)."
  }

  git tag -a $tag -m "Kronos Desktop $Version"
  Write-Host "Created tag: $tag"

  $remotes = git remote 2>$null
  if (-not $remotes) {
    Write-Host ""
    Write-Host "Προσθέστε remote και push:"
    Write-Host "  git remote add origin https://github.com/OWNER/REPO.git"
    Write-Host "  git push -u $Remote main"
    Write-Host "  git push $Remote $tag"
    exit 0
  }

  if ($Push) {
    git push $Remote $tag
    Write-Host "Pushed $tag -> $Remote (το workflow Desktop Electron NSIS θα δημοσιεύσει Release)."
  } else {
    Write-Host ""
    Write-Host "Επόμενο: git push $Remote $tag"
  }
} finally {
  Pop-Location
}
