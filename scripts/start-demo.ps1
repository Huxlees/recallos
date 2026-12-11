param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5080,
    [string] $DatabaseFile,
    [switch] $ManualRecovery,
    [switch] $SkipWebBuild,
    [switch] $SkipRestore
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$runDirectory = Join-Path $root '.run'
$toolDirectory = Join-Path $root '.tooling'
$localSdk = Join-Path $toolDirectory 'dotnet/dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { 'dotnet' }
$env:DOTNET_CLI_HOME = Join-Path $toolDirectory 'cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$localNuget = Join-Path $toolDirectory 'packages'
if (Test-Path -LiteralPath $localNuget) {
    $env:NUGET_PACKAGES = $localNuget
}

if (-not $SkipWebBuild) {
    Push-Location (Join-Path $root 'web')
    try {
        $npmCommand = if ($IsWindows) { 'npm.cmd' } else { 'npm' }
        & $npmCommand run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
    } finally {
        Pop-Location
    }
}
$webBuild = Join-Path $root 'web/dist'
if (-not (Test-Path -LiteralPath (Join-Path $webBuild 'index.html'))) {
    throw 'Build the frontend before starting the demo.'
}

$null = New-Item -ItemType Directory -Path $runDirectory -Force
if (-not $DatabaseFile) { $DatabaseFile = Join-Path $runDirectory 'recallos.db' }
$env:ASPNETCORE_WEBROOT = $webBuild
$env:RecallOS__DemoMode = 'true'
$env:RecallOS__EnableWorker = if ($ManualRecovery) { 'false' } else { 'true' }
$env:RecallOS__DatabaseProvider = 'Sqlite'
$env:RecallOS__KeyDirectory = Join-Path $runDirectory 'keys'
$env:ConnectionStrings__RecallOS = "Data Source=$DatabaseFile;Default Timeout=10"
$arguments = @('run', '--project', (Join-Path $root 'src/RecallOS.Api/RecallOS.Api.csproj'), '--no-launch-profile')
if ($SkipRestore) { $arguments += '--no-restore' }
& $dotnetCommand @arguments --urls "http://127.0.0.1:$Port"
exit $LASTEXITCODE
