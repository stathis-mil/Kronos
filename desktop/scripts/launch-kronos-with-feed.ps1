# Launch installed Kronos with generic update feed (local updater test).
# Usage (from desktop/):
#   .\scripts\launch-kronos-with-feed.ps1
#   .\scripts\launch-kronos-with-feed.ps1 -FeedUrl "http://127.0.0.1:8765/" -Port 8765

param(
  [string]$FeedUrl = "http://127.0.0.1:8765/",
  [int]$Port = 8765,
  [string]$InstallerDir = "",
  [switch]$NoServe
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$desktopDir = Split-Path -Parent $scriptDir

if (-not $InstallerDir) {
  $InstallerDir = Join-Path $desktopDir "dist\installer"
}

if (-not $FeedUrl.EndsWith("/")) {
  $FeedUrl = "$FeedUrl/"
}

$kronosExe = Join-Path $env:LOCALAPPDATA "Programs\Kronos\Kronos.exe"
if (-not (Test-Path $kronosExe)) {
  $kronosExe = Join-Path $env:LOCALAPPDATA "Programs\kronos-desktop\Kronos.exe"
}
if (-not (Test-Path $kronosExe)) {
  $kronosExe = Join-Path ${env:ProgramFiles} "Kronos\Kronos.exe"
}
if (-not (Test-Path $kronosExe)) {
  Write-Error "Kronos.exe not found (check LocalAppData\Programs\Kronos)."
}

if (-not $NoServe) {
  if (-not (Test-Path $InstallerDir)) {
    Write-Error "Feed folder missing: $InstallerDir - run npm run dist:updates first."
  }
  Write-Host "Feed server on port $Port (dir: $InstallerDir)"
  Start-Process -FilePath "node" -ArgumentList @(
    (Join-Path $scriptDir "serve-update-feed.cjs"),
    "$Port",
    $InstallerDir
  ) -WorkingDirectory $desktopDir -WindowStyle Normal
  Start-Sleep -Seconds 1
}

Write-Host "KRONOS_UPDATE_BASE_URL=$FeedUrl"
$env:KRONOS_UPDATE_BASE_URL = $FeedUrl
Start-Process -FilePath $kronosExe
Write-Host "Kronos started - check for updates from toolbar or Help menu after login."
