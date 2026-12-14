# RecallOS verification

Run the API and browser checks against disposable synthetic data. The browser harness applies the selected migration set and starts the app on loopback.

```powershell
dotnet restore tests/RecallOS.Tests/RecallOS.Tests.csproj --locked-mode
dotnet test tests/RecallOS.Tests/RecallOS.Tests.csproj --no-restore
npm --prefix web ci
npm --prefix web test
Push-Location web
npx playwright install chromium
Pop-Location
pwsh -File scripts/test-browser.ps1 -VerifyDemoBoundary
```

`-VerifyDemoBoundary` checks that non-demo startup refuses the seeded database. It then starts a clean non-demo database on loopback HTTPS with a disposable test certificate and checks that the published fixture credentials return HTTP 401 without creating a session.

For PostgreSQL 17, set `RECALLOS_TEST_POSTGRES` to a fresh database connection string and run the same browser checks.

```powershell
pwsh -File scripts/test-browser.ps1 -SkipBuild -UsePostgres -Port 5082
```

GitHub Actions provides a disposable PostgreSQL service and runs the SQLite and PostgreSQL suites independently. It then builds the local demonstration container. [Recorded test results](../evidence/TEST_EVIDENCE.md)
