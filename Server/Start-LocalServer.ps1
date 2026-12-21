$ErrorActionPreference = 'Stop'

$configFile = Join-Path $PSScriptRoot '.env'
if (-not (Test-Path -LiteralPath $configFile)) {
    throw 'Missing Server/.env. Configure LOVECHRONICLE_DB and LOVECHRONICLE_ADMIN_KEY first.'
}

foreach ($line in Get-Content -LiteralPath $configFile) {
    if ($line -match '^\s*([A-Z_][A-Z_0-9]*)=(.*)$') {
        [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process')
    }
}

if (-not $env:LOVECHRONICLE_DB -or -not $env:LOVECHRONICLE_ADMIN_KEY) {
    throw 'LOVECHRONICLE_DB and LOVECHRONICLE_ADMIN_KEY must be configured in Server/.env.'
}

$addresses = @('http://127.0.0.1:5078')
if ($env:LOVECHRONICLE_LAN_ADDRESS) {
    $address = $env:LOVECHRONICLE_LAN_ADDRESS.Trim()
    $localAddress = Get-NetIPAddress -AddressFamily IPv4 -IPAddress $address -ErrorAction SilentlyContinue
    if (-not $localAddress) {
        throw "The configured LAN address $address is no longer assigned to this PC. Update Server/.env."
    }
    $addresses += "http://${address}:5078"
}

$alreadyRunning = $false
try {
    $health = Invoke-RestMethod -Uri 'http://127.0.0.1:5078/health' -TimeoutSec 3
    $alreadyRunning = $health.status -eq 'ok'
} catch {
    # The API is not running yet.
}

if ($alreadyRunning) {
    foreach ($url in $addresses) {
        try { $health = Invoke-RestMethod -Uri "$url/health" -TimeoutSec 3 }
        catch { throw "The existing API is not listening on $url. Restart it to apply the LAN settings." }
        if ($health.status -ne 'ok') { throw "The existing API failed its health check at $url." }
    }
    Write-Host "LoveChronicle API is already running at $($addresses -join ', ')."
    exit 0
}

$project = Join-Path $PSScriptRoot 'LoveChronicle.Api/LoveChronicle.Api.csproj'
& dotnet run --project $project --no-launch-profile --urls ($addresses -join ';')
exit $LASTEXITCODE
