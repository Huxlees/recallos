# RecallOS submission package

**RecallOS** helps outpatient teams recover missed follow-ups. The local demonstration identifies overdue cases, applies a versioned policy, simulates outreach, and routes replies to staff for scheduling, escalation, and evidence-backed resolution.

## Reviewer walkthrough

1. Sign in as the synthetic clinic administrator and open the Command Center.
2. Run the due-work engine and open a case awaiting contact approval. Preview and record the simulated attempt.
3. Simulate a callback reply. Record the staff review and schedule the callback in a free slot.
4. Verify the appointment disposition from the case with a synthetic reference and source. Open the audit trail and show the recorded reviewer, reason, timestamp, and correlation.
5. Open Analytics and compare the distinct delivery, reply, booking, and verified outcome counts. Open the Evaluation Lab for the reproducible classifier evidence.

Use the step-by-step [demo guide](DEMO_GUIDE.md), the [evidence index](../evidence/FINAL_EVIDENCE_INDEX.md), and the [release audit](RELEASE_AUDIT.md) for the complete local review.

## Feature catalogue

| Workflow | What the reviewer can exercise |
| --- | --- |
| Clinic workspace | Sign in as staff with different roles, search synthetic patients, and open the persisted case queue and timeline. |
| Recovery and outreach | Configure versioned policies, run due checks, preview consent-aware messages, and inspect simulated receipts and retry history. |
| Reply review and escalation | Route ambiguous replies for staff review, record an override, assign follow-up tasks, and trace escalation decisions. |
| Scheduling and closure | Book and reschedule callbacks, reject conflicts, and verify an outcome with an authorized actor, evidence, and timestamp. |
| Reporting and integrations | Inspect the dashboard and audit trail, reconcile operational counts, and exercise health checks and the local import and export adapters. |
| Evaluation | Reset the 100-case clinic and rerun the labeled reply benchmark. |

See the [architecture diagram](ARCHITECTURE.md) for the system boundaries and the [requirements matrix](PRODUCT_REQUIREMENTS.md) for detailed acceptance criteria.

## Future roadmap

- Validate the workflow and reporting assumptions with clinic staff using synthetic cases.
- Broaden the labeled reply corpus and compare a local model against the baseline when a supported runtime is available.
- Evaluate interoperability, consent enforcement, and operational recovery against vendor sandboxes before proposing live integrations.

## Package files

| File or folder | Purpose |
| --- | --- |
| `Start-RecallOS.ps1` | Starts the extracted app on loopback. Use `-ManualRecovery` to run due checks on demand. |
| `app/` and `runtime/` | Windows x64 application and bundled .NET 10 runtime. |
| `docs/` and `evidence/` | Walkthrough, usage, verification, and limitations. |
| `tests/RecallOS.Tests/` and `web/e2e/` | Offline test references linked from the evidence. Use the source archive to run the test suites. |
| `manifest.json` and the sibling `.sha256` file | File-level digests, source commit, and archive integrity. |

The source archive mirrors the release tag and includes the tests and setup. A complete source checkout also has the package verifier. Install or locate the workspace Windows x64 runtime, then build and test the ZIP from the checkout.

```powershell
$revision = git rev-parse 'prompt-27-package^{}'
pwsh -File scripts/package-demo.ps1 -BundleWindowsRuntime -SourceRevision $revision
$zip = Get-ChildItem .run/delivery -Filter 'RecallOS-*.zip' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
pwsh -File scripts/verify-demo-bundle.ps1 -Archive $zip.FullName -SourceRevision $revision
```

The included sample accounts and records are synthetic. The organizer's artifact list and rubric remain unverified. [Judging review](RUBRIC_REVIEW.md)
