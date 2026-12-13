# RecallOS

RecallOS helps clinic teams recover missed and unresolved follow-ups. It detects cases that need action, applies clinic policy, records simulated outreach and replies, and routes work to staff for review, scheduling, escalation, and verified resolution.

The synthetic build runs locally with a deterministic classifier and simulated integrations.

## Run the demo

The extracted Windows x64 package runs with PowerShell 7 and its included .NET runtime. Open a terminal in the extracted folder and run `pwsh -File Start-RecallOS.ps1 -ManualRecovery`.

For a source checkout, use a .NET 10 SDK with ASP.NET Core runtime 10.0.16 or later in the .NET 10 series, Node.js 22.12 or later, and PowerShell 7. Run these commands from the repository root.

```powershell
dotnet restore src/RecallOS.Api/RecallOS.Api.csproj --locked-mode
npm --prefix web ci
pwsh -File scripts/start-demo.ps1
```

Open [the local console](http://127.0.0.1:5080) and select **Use synthetic demo**. Add `-ManualRecovery` to control when the engine runs from **Recovery automation**. The script detects the workspace-local SDK when available. On a running Docker host, use `docker compose up --build --wait`. The [demo guide](docs/DEMO_GUIDE.md) includes the local release launcher, sample accounts, walkthrough, and database recovery steps.

The [container guide](docs/CONTAINER_SETUP.md) covers startup, readiness, backup, restore, and PostgreSQL verification.

## Run the tests

```powershell
dotnet restore tests/RecallOS.Tests/RecallOS.Tests.csproj --locked-mode
dotnet test tests/RecallOS.Tests/RecallOS.Tests.csproj --no-restore
npm --prefix web test
Push-Location web
npx playwright install chromium
Pop-Location
pwsh -File scripts/test-browser.ps1
```

| Start here | What it covers |
| --- | --- |
| [Onboarding](docs/00_START_HERE.md) | Current status, reading order, and local tooling |
| [Charter](docs/PROJECT_CHARTER.md) | Product goal, scope, and definition of done |
| [Roadmap](docs/IMPLEMENTATION_ROADMAP.md) | All 28 prompts, dependencies, and exit criteria |
| [Requirements](docs/RELEASE_AUDIT.md) | Evidence for all 30 requirements |
| [Architecture](docs/ARCHITECTURE.md) | System boundaries, workflow, persistence, and interfaces |
| [Evidence](evidence/FINAL_EVIDENCE_INDEX.md) | Verification records and competition artifacts |
| [Judging review](docs/RUBRIC_REVIEW.md) | Five weighted criteria and where to verify them |
| [Submission package](docs/SUBMISSION_PACKAGE.md) | Reviewer walkthrough, contents, and integrity checks |
