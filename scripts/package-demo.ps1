param(
    [switch] $SkipWebBuild,
    [switch] $BundleWindowsRuntime,
    [ValidatePattern('^[0-9a-f]{40}$')] [string] $SourceRevision
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$toolDirectory = Join-Path $root '.tooling'
$sdk = Join-Path $toolDirectory 'dotnet/dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $sdk) { $sdk } else { (Get-Command dotnet).Source }
if (-not $SourceRevision -and (Test-Path -LiteralPath (Join-Path $root '.git'))) {
    $SourceRevision = (git -C $root rev-parse --verify HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Could not identify the package source revision.' }
}
$env:DOTNET_CLI_HOME = Join-Path $toolDirectory 'cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$localNuget = Join-Path $toolDirectory 'packages'
if (Test-Path -LiteralPath $localNuget) { $env:NUGET_PACKAGES = $localNuget }
$npmCommand = if ($IsWindows) { 'npm.cmd' } else { 'npm' }

if (-not $SkipWebBuild) {
    Push-Location (Join-Path $root 'web')
    try {
        & $npmCommand run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
    } finally { Pop-Location }
}

$delivery = Join-Path $root '.run/delivery'
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss')
$bundle = Join-Path $delivery "RecallOS-$stamp"
$app = Join-Path $bundle 'app'
$null = New-Item -ItemType Directory -Path $bundle -Force
& $dotnetCommand publish (Join-Path $root 'src/RecallOS.Api/RecallOS.Api.csproj') -c Release --no-restore -p:UseAppHost=false -p:DebugType=None -p:DebugSymbols=false -o $app
if ($LASTEXITCODE -ne 0) { throw 'API publish failed.' }
$webRoot = Join-Path $app 'wwwroot'
$null = New-Item -ItemType Directory -Path $webRoot -Force
Copy-Item -Path (Join-Path $root 'web/dist/*') -Destination $webRoot -Recurse
Copy-Item -LiteralPath (Join-Path $root 'scripts/start-bundle.ps1') -Destination (Join-Path $bundle 'Start-RecallOS.ps1')
Copy-Item -LiteralPath (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') -Destination $bundle
Copy-Item -LiteralPath (Join-Path $root 'docs') -Destination (Join-Path $bundle 'docs') -Recurse
$evidence = Join-Path $bundle 'evidence'
$null = New-Item -ItemType Directory -Path $evidence
Get-ChildItem -LiteralPath (Join-Path $root 'evidence') | Where-Object Name -ne 'local' |
    Copy-Item -Destination $evidence -Recurse
foreach ($reference in @(
    @{ Directory = 'tests/RecallOS.Tests'; Filter = '*Tests.cs' },
    @{ Directory = 'web/e2e'; Filter = '*.spec.ts' }
)) {
    $destination = Join-Path $bundle $reference.Directory
    $null = New-Item -ItemType Directory -Path $destination -Force
    Get-ChildItem -LiteralPath (Join-Path $root $reference.Directory) -File -Filter $reference.Filter |
        Copy-Item -Destination $destination
}
if ($BundleWindowsRuntime) {
    $runtimeSource = Join-Path $toolDirectory 'dotnet'
    $runtime = Join-Path $bundle 'runtime'
    $null = New-Item -ItemType Directory -Path $runtime -Force
    foreach ($name in @('dotnet.exe', 'LICENSE.txt', 'ThirdPartyNotices.txt')) {
        Copy-Item -LiteralPath (Join-Path $runtimeSource $name) -Destination $runtime
    }
    foreach ($part in @('host/fxr/10.0.16', 'shared/Microsoft.NETCore.App/10.0.16', 'shared/Microsoft.AspNetCore.App/10.0.16')) {
        $destination = Join-Path $runtime $part
        $null = New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force
        Copy-Item -LiteralPath (Join-Path $runtimeSource $part) -Destination $destination -Recurse
    }
}

$files = @(Get-ChildItem -LiteralPath $bundle -Recurse -File | Sort-Object FullName | ForEach-Object {
    [ordered]@{
        path = [IO.Path]::GetRelativePath($bundle, $_.FullName).Replace([char]92, [char]47)
        bytes = $_.Length
        sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
[ordered]@{
    formatVersion = 1
    sourceRevision = $SourceRevision
    runtime = if ($BundleWindowsRuntime) { 'Windows x64 .NET and ASP.NET Core 10.0.16' } else { 'Requires compatible .NET 10 runtime' }
    files = $files
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $bundle 'manifest.json') -Encoding utf8

$zip = "$bundle.zip"
Compress-Archive -LiteralPath $bundle -DestinationPath $zip
$checksum = Get-FileHash -LiteralPath $zip -Algorithm SHA256
($checksum.Hash.ToLowerInvariant() + '  ' + (Split-Path -Leaf $zip)) | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
$checksum | Select-Object Path, Hash
