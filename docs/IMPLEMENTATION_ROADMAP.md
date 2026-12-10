# Implementation roadmap

The shared brief defines six phases and 28 prompts. The planned build proves an overdue case can reach authorized, auditable resolution before expanding across the full functionality. Phase exits depend on observable behavior and test results. See the [requirements matrix](PRODUCT_REQUIREMENTS.md) for feature-level coverage.

## Milestones and exit criteria

| Phase | Prompts | Work in sequence | Exit criteria |
| --- | --- | --- | --- |
| Foundation | 00–03 | Bootstrap, discovery, detailed requirements, then system and workflow design. | Product scope, traceability, authorization matrix, state transitions, schema, and API contracts reviewed. Open assumptions have an owner or a validation step. |
| Platform | 04–05 | Set up Git, .NET 10, React, EF Core migrations, development scripts, OpenAPI, health, CI, and staff identity. | A fresh checkout builds and runs, a demo database migrates, synthetic staff can sign in, and role and tenant checks pass. |
| Business workflows | 06–12 | Build patients and follow-ups, recovery, communications, classification, staff review, escalations, tasks, scheduling, and outcomes. | One overdue case runs through simulated contact, reply triage, staff action, scheduling or escalation, and verified closure. Retry and restart behaviors are demonstrated and recorded. |
| Complete UI and integrations | 13–16 | Finish operational routes, wire dashboard and analytics, add versioned policy controls, and build import/export and local adapters. | Every required screen performs its supported actions. Metrics reconcile with fixtures. Imports validate safely and policy edits leave existing workflows on their pinned versions. |
| Reliability | 17–21 | Add operational audit and health, conduct security review, run full QA, build the resettable synthetic demo, and measure reliability and performance. | Record test suites and known failures, measure baseline classification, exercise at least 100 varied synthetic follow-up scenarios, and retain failure and restart evidence. |
| Delivery | 22–27 | Verify local/container setup, audit all requirements, fix gaps, assemble evidence, review against official rules, and prepare submission. | Complete a fresh setup and final test run, record requirement statuses and limitations, and package the demo and release artifacts for approval. |

## Prompt-by-prompt execution

| Prompt | Deliverable and dependency |
| --- | --- |
| 00 | Repository planning documents, operating rules, risks, architecture baseline, and evidence structure. |
| 01 | Discovery and evidence checklist. Draft five personas, 15 user stories, 20 operational scenarios, 10 failure scenarios, and 10 interview questions. Identify the actual competition materials. |
| 02 | Detailed requirements and verification criteria for R01–R30, built from reviewed discovery. |
| 03 | Architecture, database, API, and state/transition contracts, built from approved requirements. |
| 04 | Working backend, frontend, migrations, OpenAPI, CI, and startup checks, built from reviewed contracts. |
| 05 | Identity, roles, and tenant enforcement, with denial and isolation tests. |
| 06 | Patient directory and follow-up work queue, with synthetic records and due-time ownership. |
| 07 | Deterministic workflow state machine, policies, durable job handling, and transition evidence. |
| 08 | Template and communication lifecycle through the local simulator, with approval, consent, and retry integration. |
| 09 | Structured intent classifier and evaluation corpus. Assess a local model only after baseline verification. |
| 10 | Inbox, assignment, review and override, with audit and safe routing. |
| 11 | Escalation and task board for operational exceptions, including workload and due dates. |
| 12 | Scheduling, rescheduling, and staff verification, with conflict and closure checks. |
| 13 | Complete accessible operational UI on top of the tested workflows. |
| 14 | Data-driven dashboards, recovery funnel, trends, filters, and reports with checked denominators. |
| 15 | Policy editor, validated activation, version history, and simulation against synthetic cases. |
| 16 | CSV validation/import/export, webhook/API contracts, and working local integration adapters. |
| 17 | Audit center, correlation, worker/database health, failure history, and in-app alerts. |
| 18 | Defensive security review, remediation and regression results, and a record of residual risks. |
| 19 | Unit, API, database, frontend, and browser suite with actual results and coverage. |
| 20 | Resettable judge environment, at least 100 varied synthetic scenarios, and a scripted lifecycle. |
| 21 | Repeatable load, restart, and failure recovery results with environment and workload details. |
| 22 | Reproducible Docker deployment, environment setup, migration, seeding, health, backup, and restore guides. |
| 23 | Independent requirement-by-requirement audit, with prioritized fixes and evidence gaps. |
| 24 | Approved fixes in order of security, integrity, workflow impact, and usability, followed by rerun evidence. |
| 25 | Evidence index covering product, architecture, development, testing, evaluation, security, deployment, demo, and limitations. |
| 26 | Review the release candidate against the organizer's verified rubric and propose the highest-value improvements. |
| 27 | Prepare the final README, judging walkthrough, release artifacts, and submission materials. Publication and submission require explicit authorization. |

## Critical path

The platform must establish tenant-aware identity and migrations before feature APIs rely on them. The case state machine and policy rules drive durable job execution. Once a simulated outreach attempt and reply can be persisted and deduplicated, staff can review the reply and close the case with evidence. Audit capture and end-to-end tests start on that path and expand alongside the feature set. The dedicated reliability phase validates the full product and exercises failure recovery.

Use a relative schedule until the organizer deadline is confirmed. If the original 27-day planning window still applies, use days 1–3 for foundation, 4–6 for platform, 7–14 for business workflows, 15–19 for complete UI and integrations, 20–23 for reliability, and 24–27 for delivery. This is a planning estimate subject to tooling availability, review feedback, and the confirmed rubric.

## Execution

The product owner authorized autonomous local implementation across phases and a separate Git push with a remark for each prompt. Record prompt and phase evidence in the [implementation log](../evidence/IMPLEMENTATION_LOG.md). Follow the [checkpoint procedure](EXECUTION_PROMPT.md#git-checkpoints-for-the-challenge) to preserve the challenge history.
