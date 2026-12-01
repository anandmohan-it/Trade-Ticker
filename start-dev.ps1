<#
.SYNOPSIS
    Starts all .NET 10 microservices and the Angular 22 UI for Trade-Ticker.
#>
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$backend = Join-Path $root 'backend'
$frontend = Join-Path $root 'frontend'

$dotnetVersion = dotnet --version
if (-not $dotnetVersion.StartsWith('10.')) {
    Write-Warning "Detected .NET SDK $dotnetVersion. Backend projects target net10.0 (.NET 10 SDK required)."
}

$services = @(
    @{ Name = 'MarketData.Api';     Path = 'src/Services/MarketData.Api/MarketData.Api.csproj' },
    @{ Name = 'Notification.Api';   Path = 'src/Services/Notification.Api/Notification.Api.csproj' },
    @{ Name = 'Recommendation.Api'; Path = 'src/Services/Recommendation.Api/Recommendation.Api.csproj' },
    @{ Name = 'ApiGateway';         Path = 'src/Gateway/ApiGateway/ApiGateway.csproj' }
)

foreach ($svc in $services) {
    $projPath = Join-Path $backend $svc.Path
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "Write-Host 'Starting $($svc.Name)...' -ForegroundColor Cyan; dotnet run --project `"$projPath`""
}

Start-Process cmd -ArgumentList "/k", "cd /d `"$frontend`" && npm start"
Write-Host "Launched all 4 .NET 10 services (5100-5103) and Angular UI (http://localhost:4200)." -ForegroundColor Green
