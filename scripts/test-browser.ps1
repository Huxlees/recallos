param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5081,
    [switch] $SkipBuild,
    [switch] $UsePostgres,
    [switch] $VerifyDemoBoundary,
    [string] $TestName
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$runDirectory = Join-Path $root ('.run/test-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $runDirectory -Force
$toolDirectory = Join-Path $root '.tooling'
$localSdk = Join-Path $toolDirectory 'dotnet/dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { (Get-Command dotnet).Source }
$npmCommand = if ($IsWindows) { 'npm.cmd' } else { 'npm' }
$env:DOTNET_CLI_HOME = Join-Path $toolDirectory 'cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$localNuget = Join-Path $toolDirectory 'packages'
if (Test-Path -LiteralPath $localNuget) { $env:NUGET_PACKAGES = $localNuget }
$localBrowsers = Join-Path $toolDirectory 'playwright'
if (Test-Path -LiteralPath $localBrowsers) { $env:PLAYWRIGHT_BROWSERS_PATH = $localBrowsers }

$api = Join-Path $root 'src/RecallOS.Api'
$web = Join-Path $root 'web'
if (-not $SkipBuild) {
    & $dotnetCommand build (Join-Path $api 'RecallOS.Api.csproj') --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
    Push-Location $web
    try {
        & $npmCommand run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
    } finally {
        Pop-Location
    }
}

$env:ASPNETCORE_WEBROOT = Join-Path $web 'dist'
$env:RecallOS__DemoMode = 'true'
$env:RecallOS__BrowserTestMode = 'true'
$env:RecallOS__EnableWorker = 'false'
$env:RecallOS__KeyDirectory = Join-Path $runDirectory 'keys'
if ($UsePostgres) {
    if (-not $env:RECALLOS_TEST_POSTGRES) { throw 'Set RECALLOS_TEST_POSTGRES to a disposable PostgreSQL test database.' }
    $env:RecallOS__DatabaseProvider = 'Postgres'
    $env:ConnectionStrings__RecallOS = $env:RECALLOS_TEST_POSTGRES
} else {
    $env:RecallOS__DatabaseProvider = 'Sqlite'
    $database = Join-Path $runDirectory 'synthetic-test.db'
    $env:ConnectionStrings__RecallOS = "Data Source=$database;Default Timeout=10"
}
$env:RECALLOS_TEST_URL = "http://127.0.0.1:$Port"
$entryPoint = Join-Path $api 'bin/Debug/net10.0/RecallOS.Api.dll'
$serverLog = Join-Path $runDirectory 'server.log'
$processOptions = @{
    FilePath = $dotnetCommand
    ArgumentList = @("`"$entryPoint`"", '--urls', $env:RECALLOS_TEST_URL)
    WorkingDirectory = $api
    PassThru = $true
    RedirectStandardOutput = $serverLog
    RedirectStandardError = (Join-Path $runDirectory 'server.stderr.log')
}
if ($IsWindows) { $processOptions.WindowStyle = 'Hidden' }
$server = Start-Process @processOptions
try {
    $ready = $false
    for ($attempt = 0; $attempt -lt 25 -and -not $ready; $attempt++) {
        if ($server.HasExited) { throw 'The local test host stopped before it became ready.' }
        try {
            $ready = (Invoke-RestMethod -Uri "$env:RECALLOS_TEST_URL/health/ready" -NoProxy -TimeoutSec 2).status -eq 'ready'
        } catch {
            Start-Sleep -Milliseconds 250
        }
    }
    if (-not $ready) { throw 'The local test host did not become ready.' }
    Push-Location $web
    try {
        $browserCommand = @('run', 'test:e2e')
        if ($TestName) { $browserCommand += @('--', '--grep', $TestName) }
        & $npmCommand @browserCommand
        if ($LASTEXITCODE -ne 0) { throw 'Browser tests failed.' }
    } finally {
        Pop-Location
    }
} catch {
    Get-Content -LiteralPath $serverLog -Tail 30 -ErrorAction SilentlyContinue
    throw
} finally {
    if (-not $server.HasExited) {
        Stop-Process -Id $server.Id
        $server.WaitForExit(5000) | Out-Null
    }
}

if ($VerifyDemoBoundary) {
    $env:RecallOS__DemoMode = 'false'
    $processOptions.RedirectStandardOutput = Join-Path $runDirectory 'non-demo.log'
    $processOptions.RedirectStandardError = Join-Path $runDirectory 'non-demo.stderr.log'
    $nonDemo = Start-Process @processOptions
    try {
        if (-not $nonDemo.WaitForExit(12000) -or $nonDemo.ExitCode -ne 1) {
            throw 'Non-demo startup did not reject the seeded database.'
        }
        $diagnostic = Get-Content -LiteralPath $processOptions.RedirectStandardError -Raw
        if ($diagnostic -notmatch 'Enable demo mode or configure a separate database') {
            throw 'Non-demo startup stopped for a reason other than the demo boundary.'
        }
        Write-Host 'Non-demo startup rejected the seeded synthetic database.'
    } finally {
        if (-not $nonDemo.HasExited) { Stop-Process -Id $nonDemo.Id }
    }

    $certificatePath = Join-Path $runDirectory 'non-demo-test.pfx'
    $certificatePassword = [Guid]::NewGuid().ToString('N')
    $key = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
            'CN=localhost', $key, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $now = [DateTimeOffset]::UtcNow
        $certificate = $request.CreateSelfSigned($now.AddMinutes(-1), $now.AddHours(1))
        try {
            [IO.File]::WriteAllBytes($certificatePath, $certificate.Export(
                [System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $certificatePassword))
        } finally { $certificate.Dispose() }
    } finally { $key.Dispose() }

    $env:RecallOS__DatabaseProvider = 'Sqlite'
    $env:ConnectionStrings__RecallOS = 'Data Source=' + (Join-Path $runDirectory 'non-demo.db')
    $env:ASPNETCORE_Kestrel__Certificates__Default__Path = $certificatePath
    $env:ASPNETCORE_Kestrel__Certificates__Default__Password = $certificatePassword
    $httpsUrl = "https://127.0.0.1:$Port"
    $processOptions.ArgumentList = @("`"$entryPoint`"", '--urls', $httpsUrl)
    $processOptions.RedirectStandardOutput = Join-Path $runDirectory 'non-demo-fresh.log'
    $processOptions.RedirectStandardError = Join-Path $runDirectory 'non-demo-fresh.stderr.log'
    $isolated = Start-Process @processOptions
    try {
        $https = @{ NoProxy = $true; SkipCertificateCheck = $true; TimeoutSec = 2 }
        $configuration = $null
        for ($attempt = 0; $attempt -lt 25 -and $null -eq $configuration; $attempt++) {
            if ($isolated.HasExited) { throw 'The clean non-demo test host exited during startup.' }
            try { $configuration = Invoke-RestMethod -Uri "$httpsUrl/api/config" @https }
            catch { Start-Sleep -Milliseconds 250 }
        }
        if ($null -eq $configuration -or $configuration.demoMode -ne $false) {
            throw 'The clean non-demo test host did not report demo mode disabled.'
        }
        $guest = Invoke-RestMethod -Uri "$httpsUrl/api/auth/csrf" @https -SessionVariable guestSession
        $denied = Invoke-WebRequest -Uri "$httpsUrl/api/auth/login" @https -WebSession $guestSession `
            -Method Post -Headers @{ 'X-Recall-CSRF' = $guest.token } -ContentType 'application/json' `
            -Body '{"email":"admin@recallos.test","password":"RecallDemo2026!"}' -SkipHttpErrorCheck
        $session = Invoke-WebRequest -Uri "$httpsUrl/api/session" @https -WebSession $guestSession -SkipHttpErrorCheck
        if ($denied.StatusCode -ne 401 -or $session.StatusCode -ne 401) {
            throw 'The clean non-demo host did not reject the fixture credentials and leave the caller unauthenticated.'
        }
        Write-Host 'Clean non-demo HTTPS host rejected the published synthetic credentials and issued no authenticated session.'
    } finally {
        if (-not $isolated.HasExited) {
            Stop-Process -Id $isolated.Id
            $isolated.WaitForExit(5000) | Out-Null
        }
    }
}
