param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5080,
    [string] $Dotnet,
    [switch] $ManualRecovery
)

$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot 'app'
$includedRuntime = Join-Path $PSScriptRoot 'runtime/dotnet.exe'
if (-not $Dotnet) {
    $Dotnet = if ($IsWindows -and (Test-Path -LiteralPath $includedRuntime)) { $includedRuntime } else { 'dotnet' }
}
$data = Join-Path $PSScriptRoot 'data'
$null = New-Item -ItemType Directory -Path $data -Force
$env:ASPNETCORE_WEBROOT = Join-Path $app 'wwwroot'
$env:RecallOS__DemoMode = 'true'
$env:RecallOS__EnableWorker = if ($ManualRecovery) { 'false' } else { 'true' }
$env:RecallOS__DatabaseProvider = 'Sqlite'
$env:RecallOS__KeyDirectory = Join-Path $data 'keys'
$env:ConnectionStrings__RecallOS = 'Data Source=' + (Join-Path $data 'recallos.db') + ';Default Timeout=10'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
Push-Location $app
try {
    & $Dotnet (Join-Path $app 'RecallOS.Api.dll') --urls "http://127.0.0.1:$Port"
    exit $LASTEXITCODE
} finally {
    Pop-Location
}
