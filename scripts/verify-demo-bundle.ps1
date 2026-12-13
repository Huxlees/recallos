param(
    [Parameter(Mandatory)] [string] $Archive,
    [ValidatePattern('^[0-9a-f]{40}$')] [string] $SourceRevision,
    [ValidateRange(1024, 65535)] [int] $Port = 5140
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$checksum = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
$expected = ((Get-Content -LiteralPath "$archivePath.sha256" -Raw).Trim() -split '\s+')[0]
if ($checksum -ne $expected) { throw 'The archive checksum did not match.' }

$work = Join-Path $root ('.run/bundle-verification-' + [Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $archivePath -DestinationPath $work
$bundle = Join-Path $work ([IO.Path]::GetFileNameWithoutExtension($archivePath))
$manifest = Get-Content -LiteralPath (Join-Path $bundle 'manifest.json') -Raw | ConvertFrom-Json
if ($manifest.formatVersion -ne 1 -or ($SourceRevision -and $manifest.sourceRevision -ne $SourceRevision)) {
    throw 'The package manifest does not identify the expected format and source.'
}
$entries = @(Get-ChildItem -LiteralPath $bundle -Recurse -File | Where-Object FullName -ne (Join-Path $bundle 'manifest.json'))
$entriesByPath = @{}
foreach ($entry in $entries) {
    $key = [IO.Path]::GetRelativePath($bundle, $entry.FullName).Replace([char]92, [char]47)
    $entriesByPath.Add($key, $entry)
}
foreach ($entry in $manifest.files) {
    $file = $entriesByPath[$entry.path]
    if ($null -eq $file -or $file.Length -ne $entry.bytes -or
        (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $entry.sha256) {
        throw "The extracted file does not match the manifest: $($entry.path)"
    }
    $entriesByPath.Remove($entry.path)
}
if ($entriesByPath.Count -gt 0) { throw 'The archive contains files missing from its manifest.' }

$links = 0
foreach ($document in $entries | Where-Object Extension -eq '.md') {
    foreach ($link in [regex]::Matches((Get-Content -LiteralPath $document.FullName -Raw), '\[[^\]\r\n]+\]\(([^)\s]+)\)')) {
        $destination = $link.Groups[1].Value
        if ($destination -match '^(https?://|#|mailto:)') { continue }
        $relativePath = [uri]::UnescapeDataString(($destination -split '[#?]', 2)[0])
        $target = [IO.Path]::GetFullPath((Join-Path $document.DirectoryName $relativePath))
        $withinBundle = [IO.Path]::GetRelativePath($bundle, $target)
        if ($withinBundle -eq '..' -or $withinBundle.StartsWith('..' + [IO.Path]::DirectorySeparatorChar) -or
            [IO.Path]::IsPathRooted($withinBundle) -or -not (Test-Path -LiteralPath $target)) {
            throw "Invalid local link in $($document.Name): $destination"
        }
        $links++
    }
}

$runtime = Join-Path $bundle 'runtime/dotnet.exe'
if (-not $IsWindows -or -not (Test-Path -LiteralPath $runtime)) { throw 'This rehearsal requires the Windows x64 bundle.' }
$launcher = Join-Path $bundle 'Start-RecallOS.ps1'
$options = @{
    FilePath = (Get-Command pwsh).Source
    ArgumentList = @('-NoProfile', '-File', ('"' + $launcher + '"'), '-ManualRecovery', '-Port', $Port)
    WorkingDirectory = $bundle
    WindowStyle = 'Hidden'
    PassThru = $true
    RedirectStandardOutput = Join-Path $work 'launcher.log'
    RedirectStandardError = Join-Path $work 'launcher.stderr.log'
}
$hostProcess = Start-Process @options
$url = "http://127.0.0.1:$Port"
$webSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
try {
    $ready = $false
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(35)
    do {
        if ($hostProcess.HasExited) { throw 'The packaged launcher exited before readiness.' }
        try {
            $health = Invoke-RestMethod -Uri "$url/health/ready" -NoProxy -TimeoutSec 2
            $ready = $health.status -eq 'ready' -and $health.database -and $health.worker -eq 'disabled'
        } catch {
            Start-Sleep -Milliseconds 300
        }
    } while (-not $ready -and [DateTimeOffset]::UtcNow -lt $deadline)
    if (-not $ready) { throw 'The packaged application did not become ready.' }

    $page = Invoke-WebRequest -Uri $url -NoProxy -TimeoutSec 4
    $assets = [regex]::Matches($page.Content, '(?:src|href)="(/assets/[^"]+)"')
    if ($assets.Count -lt 2) { throw 'The packaged console did not link both built assets.' }
    foreach ($asset in $assets) {
        $resource = Invoke-WebRequest -Uri ($url + $asset.Groups[1].Value) -NoProxy -TimeoutSec 4
        if ($resource.StatusCode -ne 200 -or $resource.RawContentLength -le 0) { throw 'A packaged console asset could not be loaded.' }
    }
    $csrf = Invoke-RestMethod -Uri "$url/api/auth/csrf" -WebSession $webSession -NoProxy -TimeoutSec 4
    $login = @{
        Uri = "$url/api/auth/login"; Method = 'Post'; Headers = @{ 'X-Recall-CSRF' = $csrf.token }
        WebSession = $webSession; NoProxy = $true; TimeoutSec = 4; ContentType = 'application/json'
        Body = '{"email":"admin@recallos.test","password":"RecallDemo2026!"}'
    }
    Invoke-RestMethod @login | Out-Null
    $dashboard = Invoke-RestMethod -Uri "$url/api/dashboard" -WebSession $webSession -NoProxy -TimeoutSec 4
    if ($dashboard.report.active -ne 100) { throw 'The packaged application did not seed its 100 synthetic cases.' }

    $result = [ordered]@{
        archiveSha256 = $checksum; sourceRevision = $manifest.sourceRevision; verifiedFiles = $entries.Count
        readiness = $health.status; activeSyntheticCases = $dashboard.report.active; consoleAssets = $assets.Count
        verifiedLocalLinks = $links
    } | ConvertTo-Json
    $result | Set-Content -LiteralPath (Join-Path $work 'results.json') -Encoding utf8
    $result
} finally {
    Get-Process dotnet -ErrorAction SilentlyContinue | Where-Object Path -eq $runtime | Stop-Process
    if (-not $hostProcess.HasExited) { Stop-Process -Id $hostProcess.Id }
}
