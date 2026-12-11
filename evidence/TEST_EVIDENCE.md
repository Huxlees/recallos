# Test evidence

Prompt 00 has a documentation-only baseline. Application test suites begin with platform implementation.

| Date | Check | Result | Scope |
| --- | --- | --- | --- |
| 2026-12-10 | Inspect the starting workspace and run `git status --short --branch`. | The workspace was empty and Git reported it was outside a repository. | Prompt 00 preflight |
| 2026-12-10 | Run `dotnet --list-sdks`, `node --version`, and `npm.cmd --version`. Locate Docker CLI. | .NET SDK 9.0.302, Node 22.12.0, and npm 11.6.2 were found. Docker CLI was present. | Prompt 04 setup inputs |
| 2026-12-10 | Compare the workspace inventory and requirement and prompt IDs to the brief. Validate local Markdown link targets in PowerShell. | Confirmed 15 files, 30 requirement IDs, 28 prompt IDs, and 23 valid local links. | Prompt 00 documentation |
| 2026-12-10 | Run `git diff --cached --check`, count requirement and prompt rows, and validate relative Markdown link targets. | Staged whitespace check passed. Found 30 requirement rows, 28 prompt rows, and zero missing local link targets. | `prompt-00` |
| 2026-12-11 | Count discovery personas, stories, numbered scenarios, failure cases, and interview questions in `docs/01_DISCOVERY.md`. | Verified 5 personas, 15 stories, 20 sequential scenarios, 10 failure cases, and 10 questions. Organizer materials and field validation are pending. | `prompt-01` |
| 2026-12-11 | Compare `R01`–`R30` rows in the requirements matrix with the IDs in `docs/02_ACCEPTANCE.md`, count roles, and verify local links. | All 30 IDs match, six role boundaries are defined, and all local link targets exist. This checks the acceptance specification. | `prompt-02` |
| 2026-12-11 | Compare state names and route groups in `docs/03_WORKFLOW_CONTRACTS.md` with `CaseState` and the endpoint mappings in the local application draft. Verify local links. | All eight state names and 17 core route groups match. Local link targets exist. Runtime transition, migration, and API checks remain open. | `prompt-03` |
| 2026-12-11 | Export the staged tree using `git checkout-index --all --prefix=...`. Run locked .NET restore and xUnit, `npm ci --offline`, Vitest and Vite, and `docker compose config --quiet`. Start the API with a new SQLite file and check health, synthetic login, and OpenAPI. | Windows with .NET SDK 10.0.404 and Node 22.12.0. Offline package restores succeeded, 16 xUnit and 3 Vitest tests passed, frontend built, Compose parsed, and the migrated host returned healthy and ready. Synthetic login and OpenAPI 3.1.1 passed. Docker daemon unavailable. | `prompt-04` · R26, R30 |
| 2026-12-11 | `pwsh -File scripts/test-browser.ps1 -SkipBuild -Port 5115` on the staged platform snapshot plus `identity.spec.ts`. Review GitHub Actions run `48707911555`. | Nine Playwright tests passed in 18.3 seconds, including all six roles and password change, reset, disablement, and session revocation. Separate seeded clinic organizations passed isolation checks. The initial hosted run passed the API suite and failed to install Chromium. The runner fix is included in this checkpoint. | `prompt-05` · R01–R03 |
| 2026-12-11 | Build the isolated candidate, then run `pwsh -File scripts/test-browser.ps1 -SkipBuild -Port 5116`. Review GitHub Actions run `48708312640` for the previous checkpoint. | All 10 Playwright tests passed in 20.6 seconds. The queue test covered the due window, duplicate IDs, consent changes, ownership, stale-edit denial, transitions, and timeline. The first run exposed a calendar assertion belonging to a later change. The previous checkpoint passed hosted CI, including the Docker image build. | `prompt-06` · R04–R06, R19 |

## Verification records for implementation

For each check, log requirement IDs, revision, suite or scenario, exact command, environment and fixture, recorded result, and output location. Include the number of passed, failed, and skipped tests and any known defects that affect release claims.
