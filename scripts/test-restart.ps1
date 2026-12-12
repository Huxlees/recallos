param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5126
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $root '.tooling/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = (Get-Command dotnet).Source }
$api = Join-Path $root 'src/RecallOS.Api'
$assembly = Join-Path $api 'bin/Debug/net10.0/RecallOS.Api.dll'
if (-not (Test-Path -LiteralPath $assembly)) { throw 'Build the RecallOS API before running the restart check.' }

$run = Join-Path $root ('.run/restart-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
$url = "http://127.0.0.1:$Port"
$cookies = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$options = @{
    FilePath = $dotnet
    ArgumentList = @(('"' + $assembly + '"'), '--urls', $url)
    WorkingDirectory = $api
    PassThru = $true
}
if ($IsWindows) { $options.WindowStyle = 'Hidden' }
$environment = @{
    'RecallOS__DemoMode' = 'true'
    'RecallOS__DatabaseProvider' = 'Sqlite'
    'RecallOS__KeyDirectory' = Join-Path $run 'keys'
    'ConnectionStrings__RecallOS' = 'Data Source=' + (Join-Path $run 'synthetic.db') + ';Default Timeout=10'
}

function Invoke-Local($Path, $Body = $null, $Headers = @{}) {
    $request = @{ Uri = $url + $Path; WebSession = $cookies; Headers = $Headers; NoProxy = $true; TimeoutSec = 5 }
    if ($null -ne $Body) {
        $request.Method = 'Post'
        $request.ContentType = 'application/json'
        $request.Body = ConvertTo-Json -InputObject $Body -Depth 8 -Compress
    }
    Invoke-RestMethod @request
}

function Wait-ForReady($Process, $Worker) {
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds(25)
    do {
        if ($Process.HasExited) { throw 'The local host exited before readiness.' }
        try {
            $health = Invoke-Local '/health/ready'
            if ($health.status -eq 'ready' -and $health.worker -eq $Worker) { return }
        } catch {
            Start-Sleep -Milliseconds 250
            continue
        }
        Start-Sleep -Milliseconds 250
    } while ([DateTimeOffset]::UtcNow -lt $deadline)
    throw "The host did not become ready with worker status $Worker."
}

$first = $null
$second = $null
try {
    $environment.RecallOS__EnableWorker = 'false'
    $first = Start-Process @options -Environment $environment -RedirectStandardOutput (Join-Path $run 'before.log') -RedirectStandardError (Join-Path $run 'before.stderr.log')
    Wait-ForReady $first 'disabled'
    $guest = Invoke-Local '/api/auth/csrf'
    Invoke-Local '/api/auth/login' @{ email = 'admin@recallos.test'; password = 'RecallDemo2026!' } @{ 'X-Recall-CSRF' = $guest.token } | Out-Null
    $session = Invoke-Local '/api/session'
    $headers = @{ 'X-Recall-CSRF' = $session.csrf }
    Invoke-Local '/api/policies' @{
        name = 'Synthetic restart check'; requireApproval = $false; escalateOnFailure = $true
        leadMinutes = 0; retryMinutes = 1; maxAttempts = 3
    } $headers | Out-Null
    $patient = (Invoke-Local '/api/patients?q=SYN-001').items[0]
    $case = Invoke-Local '/api/cases' @{
        patientId = $patient.id; title = 'Synthetic retry after process stop'; category = 'Callback'
        priority = 'Standard'; dueAt = [DateTimeOffset]::UtcNow.AddHours(1).ToString('O')
    } $headers
    $path = '/api/cases/' + $case.id
    Invoke-Local "$path/actions/review-contact" @{ reason = 'Prepare the controlled synthetic failure.' } $headers | Out-Null
    $draft = Invoke-Local "$path/contact-preview"
    $operation = @{ operationKey = [Guid]::NewGuid(); channel = $draft.channel; simulateFailure = $true; previewDigest = $draft.digest }
    $receipt = Invoke-Local "$path/contact" $operation $headers
    $before = Invoke-Local $path
    $retryAt = [DateTimeOffset]::FromUnixTimeMilliseconds($before.followUp.nextActionAt)
    if ($receipt.delivery -ne 'SimulatedFailed' -or $before.attempts.Count -ne 1 -or $retryAt -le [DateTimeOffset]::UtcNow) {
        throw 'The synthetic failure did not persist one failed attempt and a future retry.'
    }

    Stop-Process -Id $first.Id
    $first.WaitForExit(5000) | Out-Null
    if (-not $first.HasExited) { throw 'The first host did not stop.' }

    $environment.RecallOS__EnableWorker = 'true'
    $second = Start-Process @options -Environment $environment -RedirectStandardOutput (Join-Path $run 'after.log') -RedirectStandardError (Join-Path $run 'after.stderr.log')
    Wait-ForReady $second 'healthy'
    $restored = Invoke-Local $path
    if ($restored.followUp.nextActionAt -ne $before.followUp.nextActionAt -or
        $restored.attempts.Count -ne 1 -or $restored.attempts[0].id -ne $receipt.id) {
        throw 'The restarted host did not retain the same scheduled retry and first receipt.'
    }

    $deadline = $retryAt.AddSeconds(35)
    do {
        Start-Sleep -Milliseconds 500
        $recovered = Invoke-Local $path
    } while ($recovered.attempts.Count -lt 2 -and [DateTimeOffset]::UtcNow -lt $deadline)
    $delivery = @($recovered.attempts | Where-Object Number -eq 2)
    if ($recovered.attempts.Count -ne 2 -or $delivery.Count -ne 1 -or $delivery[0].delivery -ne 'SimulatedDelivered') {
        throw 'The restarted worker did not create exactly one successful retry.'
    }

    $replay = Invoke-Local "$path/contact" $operation $headers
    $afterReplay = Invoke-Local $path
    if ($replay.id -ne $receipt.id -or $afterReplay.attempts.Count -ne 2 -or
        (Compare-Object $afterReplay.attempts.id $recovered.attempts.id)) {
        throw 'Replaying the original operation changed the persisted attempts.'
    }

    $routes = @('/api/cases?page=1', '/api/dashboard', '/api/analytics', $path)
    $times = @(for ($index = 0; $index -lt 100; $index++) {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Local $routes[$index % $routes.Count] | Out-Null
        $timer.Elapsed.TotalMilliseconds
    }) | Sort-Object

    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.CookieContainer = $cookies.Cookies
    $handler.UseProxy = $false
    $client = [Net.Http.HttpClient]::new($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(5)
    $loadTime = [Diagnostics.Stopwatch]::StartNew()
    try {
        for ($batch = 0; $batch -lt 10; $batch++) {
            $requests = @(for ($index = 0; $index -lt 8; $index++) {
                $client.GetAsync($url + $routes[$index % $routes.Count])
            })
            [Threading.Tasks.Task]::WhenAll([Threading.Tasks.Task[]]$requests).GetAwaiter().GetResult()
            foreach ($request in $requests) {
                $response = $request.GetAwaiter().GetResult()
                try { $response.EnsureSuccessStatusCode() | Out-Null } finally { $response.Dispose() }
            }
        }
    } finally { $client.Dispose() }
    $loadTime.Stop()
    $result = [ordered]@{
        database = 'SQLite'
        hostRuntime = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription
        logicalProcessors = [Environment]::ProcessorCount
        workerRestarted = $true
        firstDelivery = $receipt.delivery
        retryDelivery = $delivery[0].delivery
        attemptsAfterReplay = 2
        retryDelaySeconds = [Math]::Round(($delivery[0].createdAt - $before.followUp.nextActionAt) / 1000, 2)
        sequentialReads = $times.Count
        routes = @('/api/cases?page=1', '/api/dashboard', '/api/analytics', '/api/cases/{id}')
        medianReadMilliseconds = [Math]::Round(($times[49] + $times[50]) / 2, 2)
        p95ReadMilliseconds = [Math]::Round($times[94], 2)
        concurrentReads = 80
        maximumConcurrentRequests = 8
        concurrentReadMilliseconds = [Math]::Round($loadTime.Elapsed.TotalMilliseconds, 2)
    }
    $json = ConvertTo-Json -InputObject $result
    $json | Set-Content -LiteralPath (Join-Path $run 'results.json')
    $json
} finally {
    foreach ($process in @($first, $second)) {
        if ($null -ne $process -and -not $process.HasExited) { Stop-Process -Id $process.Id }
    }
    Write-Host "Synthetic restart evidence: $run"
}
