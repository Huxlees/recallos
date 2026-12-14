# RecallOS

> From missed follow-ups to verified outcomes.

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![React](https://img.shields.io/badge/React-TypeScript-149ECA?logo=react&logoColor=white)](https://react.dev/)
[![Synthetic demo](https://img.shields.io/badge/data-synthetic%20only-0A7B83)](#12-security-privacy--limitations)
[![Local-first](https://img.shields.io/badge/runtime-local--first-2E7D32)](#8-getting-started)

RecallOS is a local-first healthcare operations application for outpatient teams. It finds overdue follow-ups, applies clinic policy, records simulated outreach and replies, routes exceptions to staff, and supports evidence-backed resolution.

The product is designed around a simple principle: automation should reduce operational work while authorized staff retain control of sensitive decisions.

## 1. Overview

RecallOS turns a missed follow-up into a traceable operational workflow:

`overdue case → approved contact → simulated reply → staff review → scheduling or escalation → verified outcome`

The repository contains a runnable synthetic clinic, resettable fixtures, a staff console, API and persistence layers, local integration adapters, automated tests, and judge-oriented evidence.

## 2. The Problem

Missed follow-ups are easy to lose across inboxes, spreadsheets, phone notes, and disconnected scheduling workflows. Teams need to know:

- which cases need attention now;
- whether outreach was approved, delivered, retried, or acknowledged;
- what a patient reply means operationally;
- which cases require a human decision or escalation; and
- whether an outcome is actually verified, with an accountable staff member and evidence.

RecallOS addresses this coordination gap without claiming to replace clinical judgment.

## 3. How RecallOS Works

1. Staff open the Command Center and run or inspect due follow-up work.
2. A versioned clinic policy determines eligibility, channels, retries, and escalation behavior.
3. Staff preview and approve simulated SMS, email, or manual contact.
4. An inbound reply is correlated, classified, persisted, and shown in the Response Inbox.
5. Staff review the reply, accept or override the suggestion, and record a reason.
6. The workflow creates the appropriate callback, reschedule, task, escalation, or acknowledgement path.
7. An authorized staff member verifies the outcome with a source, evidence reference, and timestamp.
8. Dashboard, analytics, timeline, and audit records reconcile to the persisted workflow events.

## 4. Key Features

| Area | Capability |
| --- | --- |
| Command Center | Due work, overdue cases, workload, alerts, and operational drill-downs |
| Patient and follow-up operations | Synthetic patient directory, ownership, due windows, pause, resume, and cancellation |
| Recovery automation | Versioned policies, durable jobs, retries, backoff, failure history, and restart recovery |
| Communications | Consent-aware previews, approval, simulated SMS/email/manual delivery, receipts, and deduplication |
| Response Inbox | Correlation, assignment, classification, review, override, annotation, and safe routing |
| Escalations and tasks | Priority, due dates, assignment, duplicate suppression, and resolution |
| Scheduling | Callback booking, rescheduling, timezone validation, and conflict protection |
| Verified outcomes | Staff-authorized completion with evidence, source, reason, and timestamp |
| Analytics and audit | Persisted metrics, recovery funnel, trends, exports, case timeline, audit center, and health |
| Evaluation Lab | Resettable 100-case fixture and repeatable classifier benchmark |

## 5. AI-Assisted Response Intelligence

RecallOS uses an AI decision-support layer to turn free-text patient replies into safe, actionable administrative work. It is deliberately narrow: it does not diagnose patients, make clinical decisions, or contact anyone autonomously.

When a reply arrives, the classifier can:

- identify acknowledgement, callback, rescheduling, unable-to-attend, reported completion, question, decline, opt-out, ambiguous, or unrecognized intent;
- extract an explicitly supplied date;
- return confidence, an explanation, and a suggested staff action; and
- route uncertain, conflicting, or unsupported replies to the Response Inbox.

The human-in-the-loop boundary is part of the product, not a disclaimer. Staff confirm the patient match, inspect the original reply, accept or override the intent, provide a reason, and choose the action. AI suggestions never close a case by themselves.

The default provider is the reproducible deterministic `baseline-en-v1` classifier. It runs offline with synthetic data and no external AI key. An optional local provider can be evaluated through the same schema validation, fallback behavior, confidence controls, staff review, and audit trail.

This demonstrates requirements **R11–R13** and **R29**. See the [classifier evaluation](docs/CLASSIFIER_EVALUATION.md) for measured results and limitations.

## 6. Product Screenshots

These images show the synthetic clinic after the reviewer walkthrough.

### Command Center

![RecallOS Command Center showing the synthetic clinic's persisted counts and follow-up queue](./evidence/demo/command-center.png)

[Open the full-size Command Center screenshot](./evidence/demo/command-center.png).

### Verified outcome

![RecallOS case showing a staff-verified appointment disposition and its evidence reference](./evidence/demo/verified-outcome.png)

[Open the full-size verified outcome screenshot](./evidence/demo/verified-outcome.png).

The [demo guide](docs/DEMO_GUIDE.md) provides the complete walkthrough, including response review, escalation, scheduling, verification, analytics, failure simulation, and deduplication.

## 7. Architecture & Technology Stack

- **Frontend:** React, TypeScript, Tailwind CSS, and accessible operational screens.
- **Backend:** ASP.NET Core on .NET 10 with typed API contracts and OpenAPI.
- **Persistence:** Entity Framework Core with SQLite for the local demo and PostgreSQL migration verification.
- **Identity:** ASP.NET Core Identity with role and clinic/organization scoping.
- **Workflow:** Deterministic state transitions, durable background recovery worker, idempotency keys, concurrency checks, and audit events.
- **Integrations:** Local communication, calendar, response, EHR/HMIS, import, and export adapters.
- **Verification:** xUnit, Vitest, Playwright, Docker, and GitHub Actions.

The [architecture document](docs/ARCHITECTURE.md) describes system boundaries, persistence, workflow transitions, and interfaces.

## 8. Getting Started

### Live synthetic demo

Open the [live Render demo](https://recallos-5ewt.onrender.com/) and select **Use synthetic demo**. The [live health check](https://recallos-5ewt.onrender.com/health/ready) reports service, database, and worker readiness.

This public deployment is for evaluation only: it uses synthetic data and demo-mode SQLite storage on Render's free tier. Do not enter real patient information or treat it as a production clinic deployment.

### Run the packaged demo

The Windows x64 package includes a .NET runtime:

```powershell
pwsh -File Start-RecallOS.ps1 -ManualRecovery
```

### Run from source

Use .NET 10, ASP.NET Core runtime 10.0.16 or later in the .NET 10 series, Node.js 22.12 or later, and PowerShell 7.

```powershell
dotnet restore src/RecallOS.Api/RecallOS.Api.csproj --locked-mode
npm --prefix web ci
pwsh -File scripts/start-demo.ps1
```

Open [http://127.0.0.1:5080](http://127.0.0.1:5080) and select **Use synthetic demo**. Use `-ManualRecovery` to control recovery runs from **Recovery automation**. Docker users can run `docker compose up --build --wait`.

The demo uses fictional clinic and patient records. Sample accounts and the full setup, recovery, and reset instructions are in the [demo guide](docs/DEMO_GUIDE.md).

## 9. Judge Walkthrough

1. Sign in as the synthetic clinic administrator and open **Command Center**.
2. Run due checks and open a case awaiting contact approval.
3. Preview and record the simulated contact; inspect the receipt and case timeline.
4. Simulate “Please call me back.” Open **Response Inbox**, review the suggested callback intent, and record the staff action.
5. Schedule the callback, then verify the outcome with a synthetic evidence reference and source.
6. Open the timeline, **Analytics**, and **Audit center** to show persisted metrics and accountability.
7. On another case, simulate “Maybe, I am not sure.” Escalate it with a reason and inspect the resulting task.
8. Open **Evaluation Lab** to review the 100-case fixture and classifier benchmark.

The [submission package](docs/SUBMISSION_PACKAGE.md) contains the reviewer walkthrough and expected evidence.

## 10. Testing & Quality Assurance

Run the layered checks against disposable synthetic data:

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

The suite covers domain transitions, persistence, restart and retry behavior, API contracts, frontend behavior, browser workflows, tenant isolation, permissions, security boundaries, reporting reconciliation, and the 100-case synthetic scenario fixture. See [QA](docs/QA.md) and the [test evidence](evidence/TEST_EVIDENCE.md).

The current local verification reruns SQLite. PostgreSQL and Docker remain environment-dependent and must be rerun with a disposable PostgreSQL service and an available Docker daemon; the repository records prior CI/provider evidence separately.

## 11. AI Evaluation Results

The committed `baseline-en-v1` benchmark covers 100 synthetic English replies with 10 examples per intent. It measures performance on this fixture. Real-world and multilingual performance remain unmeasured.

| Measure | Result |
| --- | ---: |
| Exact intent matches | 90 / 100 |
| Exact intent mismatches | 10 / 100 |
| Macro F1 | 91.3% |
| Escalation agreement | 93 / 100 |
| False escalation suggestions | 7 |
| Missed escalation suggestions | 0 |

All 10 mismatches were predicted as **Unrecognized**. Three still agreed with the expected escalation decision, so there were seven escalation disagreements. The detailed report and Evaluation Lab show per-class precision, recall, F1, and the full confusion matrix. A comparison with the optional local model remains unmeasured. [Detailed evaluation](docs/CLASSIFIER_EVALUATION.md) · [Committed benchmark JSON](evidence/demo/classifier-results.json)

## 12. Security, Privacy & Limitations

- Development, tests, demonstrations, and evidence use synthetic data only.
- The published sample credentials are reserved for demo mode. Automated checks cover non-demo startup refusal with a seeded database and non-demo sign-in rejection against a fresh database.
- Communication and integration adapters are local simulators; no real patient messages are sent.
- Model input is treated as untrusted data; provider output is validated and has no operational tools or secret access.
- Ambiguous or low-confidence classification goes to staff review.
- Clinic and organization scope, role permissions, antiforgery, replay protection, idempotency, audit events, and restart recovery are tested.
- Verified closure requires an authorized staff action, evidence or reason, and timestamp.
- A real clinic deployment would require separate review of retention, key protection, vendor credentials, hosting, clinical oversight, interoperability, and applicable law.

See the [security design](docs/SECURITY.md) and [security review](docs/SECURITY_REVIEW.md).

## 13. Requirements Coverage

RecallOS maps its product scope to 30 traceable requirements covering identity, tenant isolation, patients, follow-ups, recovery, communications, classification, scheduling, outcomes, analytics, audit, integrations, evaluation, and health.

The [release audit](docs/RELEASE_AUDIT.md) records the implementation path, verification evidence, and status for every requirement. The [requirements matrix](docs/PRODUCT_REQUIREMENTS.md) defines the acceptance criteria and phase mapping.

## 14. Codex & Competition Evidence

This repository is organized for review: product decisions, implementation phases, evidence, security review, test results, demo artifacts, and known limitations are retained as inspectable files.

- [Final evidence index](evidence/FINAL_EVIDENCE_INDEX.md)
- [Implementation log](evidence/IMPLEMENTATION_LOG.md)
- [Weighted judging review](docs/RUBRIC_REVIEW.md)
- [Submission package](docs/SUBMISSION_PACKAGE.md)
- [Scenario fixture](docs/DEMO_SCENARIOS.md)

## 15. Documentation

| Document | Purpose |
| --- | --- |
| [Start here](docs/00_START_HERE.md) | Reading order, current status, and workspace preflight |
| [Project charter](docs/PROJECT_CHARTER.md) | Product goal, scope, and definition of done |
| [Implementation roadmap](docs/IMPLEMENTATION_ROADMAP.md) | Phases, prompts, dependencies, and exit criteria |
| [Architecture](docs/ARCHITECTURE.md) | System boundaries, workflows, persistence, and interfaces |
| [Classifier evaluation](docs/CLASSIFIER_EVALUATION.md) | AI benchmark method, results, and limitations |
| [QA](docs/QA.md) | Reproducible test commands and provider checks |
| [Security](docs/SECURITY.md) | Data, model, permission, and deployment boundaries |

## 16. Roadmap & Known Limitations

- Broaden the labeled reply corpus and compare a supported local model against the deterministic baseline.
- Validate workflow and reporting assumptions with clinic staff using synthetic cases.
- Evaluate interoperability, consent enforcement, and operational recovery against vendor sandboxes before proposing live integrations.
- Complete any competition-specific packaging, event, deadline, and submission checks after the organizer's official instructions are confirmed.

Live messaging, vendor credentials, clinical deployment, and production interoperability are intentionally outside this local competition demonstration.

## 17. License & Acknowledgements

Rights in the original RecallOS materials are reserved. Third-party components and assets keep their applicable terms. [Project rights notice](LICENSE) · [Third-party inventory](docs/THIRD_PARTY.md)

RecallOS is built with .NET, ASP.NET Core, Entity Framework Core, React, TypeScript, Tailwind CSS, SQLite, PostgreSQL, Playwright, Vitest, xUnit, Docker, and GitHub Actions.
