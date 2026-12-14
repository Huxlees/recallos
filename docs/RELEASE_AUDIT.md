# Release requirements audit

This audit compares the [acceptance criteria](02_ACCEPTANCE.md) with the implementation and recorded verification for the synthetic release.

| Requirement | Evidence and finding | Status |
| --- | --- | --- |
| R01 · Authentication | Sign-in, sign-out, password change and reset, account disablement, and existing-session revocation pass the identity workflows. [Identity](../web/e2e/identity.spec.ts) | Verified |
| R02 · Staff roles | All six roles exercise permitted and denied routes. Front desk sees the scheduling projection. [Identity](../web/e2e/identity.spec.ts) | Verified |
| R03 · Clinic scope | Separate seeded organizations exercise isolation. Settings validate timezones and expose a browser-compatible value. [Settings](../web/e2e/audit.spec.ts) | Verified |
| R04 · Patients | Contact validation, lookup, consent updates, clinic-local duplicates, and empty or failed results are exercised. [Case and patient checks](../web/e2e/cases.spec.ts) | Verified |
| R05 · Follow-ups | All categories, ownership, due windows, pause, resume and cancellation have persisted tests. [Case and patient checks](../web/e2e/cases.spec.ts) | Verified |
| R06 · Lifecycle | The transition matrix and browser lifecycle cover guarded updates and attributable closure. [Transition checks](../tests/RecallOS.Tests/CaseTransitionTests.cs) | Verified |
| R07 · Recovery engine | Competing workers produce one attempt. Cancellation rolls back pending writes, and reopening the database lets the eligible job run once. Process restart preserves queued work. [Recovery tests](../tests/RecallOS.Tests/RecoveryPersistenceTests.cs) | Verified |
| R08 · Scheduling engine | The browser verifies adjacency, rescheduling and that two overlapping requests yield one booking and one conflict. Vitest directly verifies daylight-saving gaps, repeated local times, and explicit earlier/later occurrence selection through `localInstant`. [Scheduling](../web/e2e/scheduling.spec.ts) · [time conversion tests](../web/src/api.test.ts) | Verified |
| R09 · Communications | SMS, email and manual channels exercise approval, simulated delivery and failure, consent, and replay. [Communications](../web/e2e/communications.spec.ts) | Verified |
| R10 · Templates | The allowlist and preview agreement pass unit and API checks. The browser editor previews resolved text and saves the validated template. [Communications](../web/e2e/communications.spec.ts) | Verified |
| R11 · Response inbox | Tests exercise uncertain matching, role-based assignment, audited overrides, and competing reviews. [Inbox](../web/e2e/inbox.spec.ts) | Verified |
| R12 · Classification | The 100-example corpus reproduces intent, confusion, and escalation results through the API. [Classifier evidence](CLASSIFIER_EVALUATION.md) | Verified |
| R13 · Optional provider | Stub tests cover malformed or unavailable provider output, low confidence, conflicts, and baseline fallback. An actual local model comparison remains unverified. [Provider tests](../tests/RecallOS.Tests/ReplyProviderTests.cs) | Partially verified: baseline and contract |
| R14 · Retry | The controlled-clock and process checks exercise exhaustion, pause, consent, and one persisted retry. [Restart evidence](RESTART_AND_LATENCY.md) | Verified |
| R15 · Escalations | Priority, deadline, assignment and duplicate suppression pass. An intervening reply can return the case to escalation with the original open task. [Task checks](../web/e2e/tasks.spec.ts) | Verified |
| R16 · Staff tasks | Assignment, overdue filtering, notes, and resolution persist and update the open queue. [Task checks](../web/e2e/tasks.spec.ts) | Verified |
| R17 · Calendar | Booking, rescheduling, conflict rejection and cancellation pass browser checks. The controlled-clock test records completed attendance after the slot starts and verifies that the case returns to staff review. [Scheduling and outcome tests](../tests/RecallOS.Tests/RecoveryTests.cs) | Verified |
| R18 · Verified outcome | Booking, delivery, acknowledgement, and reports of completion do not increment recovery. Authorized evidence-backed completion does. [Analytics fixture](../web/e2e/analytics.spec.ts) | Verified |
| R19 · Patient timeline | The case lifecycle produces staff-attributed timeline entries under clinic and role scope. [Lifecycle](../web/e2e/recovery.spec.ts) | Verified |
| R20 · Command Center | Tests reconcile persisted counts, the due-soon drill-down, keyboard navigation, and asynchronous screen states. [Analytics fixture](../web/e2e/analytics.spec.ts) | Verified |
| R21 · Analytics | One of four past-due cases qualifies as recovered. The dashboard, trends, owner filter, and CSV reconcile. [Reporting](REPORTING.md) | Verified |
| R22 · Policy versions | Preview is read-only. Editing requires a fresh review. Existing cases remain pinned as new cases adopt the activated version. [Policy checks](../web/e2e/policies.spec.ts) | Verified |
| R23 · Audit | Case and request filters trace actor, target, reason and UTC timestamp. Audit writes and analyst reads are denied. [Audit checks](../web/e2e/audit.spec.ts) | Verified |
| R24 · Integrations | Availability and last activity reflect clinic records. The local EHR/HMIS CSV, communication, calendar, and response adapters have tests. [Adapter contracts](INTEGRATIONS.md) | Verified locally |
| R25 · CSV | Batch checks cover invalid rows, duplicate IDs, offsets, role scope, and formula protection. [Integration checks](../web/e2e/integrations.spec.ts) | Verified |
| R26 · OpenAPI and inbound events | OpenAPI loads with a staff session. Inbound events verify role, antiforgery, clinic scope, and replay identity. [Adapter contracts](INTEGRATIONS.md) | Verified locally |
| R27 · Settings | Valid settings persist and are audited. Invalid timezones and unauthorized writes are rejected. [Settings](../web/e2e/audit.spec.ts) | Verified |
| R28 · Alerts | Failure and overdue alerts deduplicate. A response alert navigates to its exact record and acknowledges with an audit entry. [Operations](OPERATIONS.md) | Verified |
| R29 · Evaluation | The resettable fixture checks 100 case paths and the separate classifier benchmark reproduces 100 replies. [Scenario fixture](DEMO_SCENARIOS.md) | Verified |
| R30 · Health | Fresh initialization, worker health, retry retention, restart and restored-container readiness pass in the recorded SQLite and CI evidence. Current local verification reran SQLite; Docker and PostgreSQL were unavailable in the independent audit environment. [Container verification](CONTAINER_SETUP.md) | Partially verified: SQLite current, provider rerun unavailable |

## Audit fixes

1. Kept one open escalation task across reply transitions.
2. Returned a conflict for a competing booking and checked the persisted result.
3. Verified that an interrupted worker rolls back before retry and that reopening the database preserves the original case.
4. Exercised appointment completion, cancellation, and template preview and save.

The release evidence also maps to all five weighted criteria supplied by the product owner. [Judging review](RUBRIC_REVIEW.md) · [Test evidence](../evidence/TEST_EVIDENCE.md)
