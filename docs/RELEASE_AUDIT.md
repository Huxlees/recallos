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
| R07 · Recovery engine | Competing workers produce one attempt. Restart preserves queued work. Cancellation before commitment needs a focused check. [Restart evidence](RESTART_AND_LATENCY.md) | Follow-up |
| R08 · Scheduling engine | The browser verifies adjacency, overlap and rescheduling. Frontend unit tests cover ambiguous local times. Simultaneous booking requests need a focused check. [Scheduling](../web/e2e/scheduling.spec.ts) | Follow-up |
| R09 · Communications | SMS, email and manual channels exercise approval, simulated delivery and failure, consent, and replay. [Communications](../web/e2e/communications.spec.ts) | Verified |
| R10 · Templates | The allowlist and preview agreement pass unit and API checks. The template editor needs a browser interaction check. [Template tests](../tests/RecallOS.Tests/MessageTemplateTests.cs) | Follow-up |
| R11 · Response inbox | Tests exercise uncertain matching, role-based assignment, audited overrides, and competing reviews. [Inbox](../web/e2e/inbox.spec.ts) | Verified |
| R12 · Classification | The 100-example corpus reproduces intent, confusion, and escalation results through the API. [Classifier evidence](CLASSIFIER_EVALUATION.md) | Verified |
| R13 · Optional provider | Stub tests cover malformed or unavailable provider output, low confidence, conflicts, and baseline fallback. Actual local model hardware was unavailable. [Provider tests](../tests/RecallOS.Tests/ReplyProviderTests.cs) | Baseline and contract verified |
| R14 · Retry | The controlled-clock and process checks exercise exhaustion, pause, consent, and one persisted retry. [Restart evidence](RESTART_AND_LATENCY.md) | Verified |
| R15 · Escalations | Priority, deadline, assignment and duplicate suppression pass on repeated escalation. An intervening reply can lead to a second open escalation. [Task checks](../web/e2e/tasks.spec.ts) | Follow-up |
| R16 · Staff tasks | Assignment, overdue filtering, notes, and resolution persist and update the open queue. [Task checks](../web/e2e/tasks.spec.ts) | Verified |
| R17 · Calendar | Booking, rescheduling, conflict rejection, and the premature completion guard pass. Positive completion and cancellation need direct tests. [Scheduling](../web/e2e/scheduling.spec.ts) | Follow-up |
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
| R30 · Health | Fresh initialization, worker health, retry retention, restart and restored-container readiness pass. [Container verification](CONTAINER_SETUP.md) | Verified locally |

## Priority follow-ups

1. Keep one open escalation task across intervening reply transitions.
2. Return a conflict for competing overlapping bookings and prove that only one booking persists.
3. Confirm that cancellation rolls back a recovery transaction and its work can run once after reopening.
4. Exercise completion, cancellation, and the template editor through their staff entry points.

The official organizer rubric remains unverified. [Test evidence](../evidence/TEST_EVIDENCE.md)
