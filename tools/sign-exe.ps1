#Requires -Version 5.1
<#
  Προαιρετική υπογραφή Windows (signtool). Αν δεν τρέχει σε environment με
  cert, κάνει exit 0 χωρίς αλλαγή (για CI/τοπικές build χωρίς PFX).

  ΠEnvironment:
    KRONOS_SIGN_PFX  — full path προς .pfx
    KRONOS_SIGN_PASS — κωδικός PFX

  Πusage:
    .\sign-exe.ps1 -File "C:\out\Kronos.exe"
#>
param(
  [Parameter(Mandatory = $true)]
  [string] $File
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path -LiteralPath $File)) {
  Write-Host "sign-exe: file not found: $File" -ForegroundColor Yellow
  exit 1
}

$pfx = $env:KRONOS_SIGN_PFX
$pass = $env:KRONOS_SIGN_PASS
if ([string]::IsNullOrWhiteSpace($pfx) -or -not (Test-Path -LiteralPath $pfx)) {
  Write-Host "sign-exe: KRONOS_SIGN_PFX not set or missing - skipping signing." -ForegroundColor DarkCyan
  exit 0
}
if ($null -eq $pass) { $pass = "" }

$signTool = Get-Command signtool -ErrorAction SilentlyContinue
if ($null -eq $signTool) {
  $sdk = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
  if (Test-Path $sdk) {
    $sig = Get-ChildItem -Path $sdk -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $sig) { $signTool = $sig }
  }
}
if ($null -eq $signTool) {
  Write-Host "sign-exe: signtool.exe not found. Install Windows SDK." -ForegroundColor Yellow
  exit 0
}

$exe = $signTool.Source
Write-Host "Signing $File ..." -ForegroundColor Cyan
& $exe sign /fd SHA256 /tr http://timestamp.digicert.com /td sha256 /f $pfx /p $pass $File
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "OK." -ForegroundColor Green
exit 0
