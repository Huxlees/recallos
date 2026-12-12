# Restart and latency verification

The synthetic restart check covers R07 and R14. It drives the running API, stops its Windows process after a simulated failure, and starts the worker against the same SQLite database and cookie-key directory. The script checks that the first receipt and exact retry timestamp survive the restart. It waits for one simulated successful retry, then replays the original operation and verifies that both persisted attempt IDs stay stable.

From a source checkout with .NET 10 and PowerShell 7.4 or later, build the API and run the check. The script uses a fresh database and writes its logs and measurements under `.run/restart-*`.

```powershell
dotnet restore src/RecallOS.Api/RecallOS.Api.csproj --locked-mode
dotnet build src/RecallOS.Api/RecallOS.Api.csproj --no-restore
pwsh -NoProfile -File scripts/test-restart.ps1 -Port 5126
```

## Observed run

| Measurement | Result |
| --- | --- |
| Environment | Windows 10.0.26300, 8 logical processors, .NET 10, SQLite and loopback HTTP |
| Workload | Default synthetic clinic seed plus one case with a one-minute retry |
| Simulated attempts after restart and replay | Two. The first failed and the retry succeeded. |
| Successful retry observed after the due timestamp | 5.10 seconds |
| API read sample | 100 sequential authenticated reads, 25 each for the case queue, dashboard, analytics, and case detail |
| Median and 95th-percentile sequential latency | 12.06 ms and 32.73 ms |
| Concurrent reads | 80 successful authenticated reads, 10 batches of up to eight, in 290.15 ms total |

The run used the Prompt 18 security checkpoint on December 12, 2026. The timing includes local HTTP and client overhead. The results describe this machine and synthetic workload.
