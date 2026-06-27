Write-Host "====================================" -ForegroundColor Cyan
Write-Host " Kronos - Starting..." -ForegroundColor Cyan
Write-Host " «Καμιά προθεσμία δεν σου ξεφεύγει.»" -ForegroundColor DarkCyan
Write-Host "====================================" -ForegroundColor Cyan
Write-Host ""

Write-Host "Checking .NET SDK..." -ForegroundColor Yellow
try {
    $version = dotnet --version
    Write-Host ".NET SDK Version: $version" -ForegroundColor Green
} catch {
    Write-Host "ERROR: .NET SDK not found!" -ForegroundColor Red
    Write-Host "Please install .NET 8.0 SDK from https://dotnet.microsoft.com/download" -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

Write-Host ""
Write-Host "Restoring packages..." -ForegroundColor Yellow
dotnet restore Kronos.slnx
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Package restore failed!" -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

Write-Host ""
Write-Host "Building project..." -ForegroundColor Yellow
dotnet build Kronos.slnx
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: Build failed!" -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

Write-Host ""
Write-Host "====================================" -ForegroundColor Cyan
Write-Host "Starting application..." -ForegroundColor Cyan
Write-Host "Default login: admin / admin123" -ForegroundColor Cyan
Write-Host "====================================" -ForegroundColor Cyan
Write-Host ""

dotnet run --project Kronos.csproj

Read-Host "Press Enter to exit"

