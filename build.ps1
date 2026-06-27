# Windows build helper: try Kronos.slnx, then Kronos.csproj on failure
# Usage: .\build.ps1  or  .\build.ps1 -Configuration Debug
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$slnx = Join-Path $PSScriptRoot 'Kronos.slnx'
$csproj = Join-Path $PSScriptRoot 'Kronos.csproj'

function Invoke-Build([string] $target) {
    Write-Host "dotnet build $target -c $Configuration"
    $null = & dotnet build $target -c $Configuration 2>&1
    return [int]$LASTEXITCODE
}

if (Test-Path $slnx) {
    $code = Invoke-Build $slnx
    if ($code -ne 0) {
        Write-Warning "Kronos.slnx build failed (exit $code). Often need .NET 9+ SDK for slnx on CLI. Trying Kronos.csproj..."
        $code2 = Invoke-Build $csproj
        exit $code2
    }
    exit 0
}

if (-not (Test-Path $csproj)) {
    Write-Error "Neither Kronos.slnx nor Kronos.csproj found in $PSScriptRoot"
    exit 1
}

$code3 = Invoke-Build $csproj
exit $code3
