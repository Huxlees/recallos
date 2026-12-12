# Workflow, data, and API contracts

The local demo uses one ASP.NET Core API and worker with SQLite persistence. The [role boundaries and acceptance criteria](02_ACCEPTANCE.md) apply at the API, database access, and reporting boundaries. These are implementation contracts to verify in the stages listed in the [roadmap](IMPLEMENTATION_ROADMAP.md).

## Case transitions

| Current state | Event | Result and guard |
| --- | --- | --- |
| `Pending`, `AwaitingResponse` | The due time or next action time arrives. | An active case is evaluated under its pinned policy and current consent. Move to `ReadyForContact` if approval is required, execute an eligible simulator action when permitted, or move to `Escalated` when staff intervention is required. |
| `ReadyForContact` | Staff approves a simulated attempt. | Check clinic ownership, staff authority, current consent, contact address, policy, and remaining attempts in the dispatch path. Record the approval and attempt against one operation key. |
| `ReadyForContact`, `Pending` | An eligible simulated attempt is recorded. | A delivered attempt moves the case to `AwaitingResponse`. A retryable failure returns it to `Pending` with a persisted next-action time. Exhaustion is retained and follows the policy exception path. |
| Any active state | A matching reply arrives. | Store the reply once and move eligible cases to `NeedsReview`. Store uncertain linkage for review without updating a case. Preserve the classifier suggestion and a separate staff decision. |
| `NeedsReview` | Staff reviews a reply. | Acknowledgement records its own event. Callback and reschedule create staff work. Escalation opens an attributable task and moves the case to `Escalated`. Opt-out updates consent and suppresses future automatic contact. |
| Any active state | Staff books or reschedules a permitted appointment or callback. | Move to `Scheduled` after the slot is reserved. Preserve the prior booking if the new slot conflicts. Record appointment status independently. |
| Any active state | An authorized reviewer verifies a terminal disposition. | Record disposition, evidence or reason, source, reviewer, and timestamp with the `Closed` transition. Only qualifying completion dispositions increase verified recovery. |
| Any active state | Authorized staff cancels with a reason. | Move to `Cancelled` and suppress pending work. Preserve related history and track cancellation separately in reporting. |
| `Closed`, `Cancelled` | An action attempts to restart processing. | Reject the transition. Late replies and consent changes may still be recorded and routed for an authorized decision. |

Pause is a separate flag on active cases. It suppresses automatic and manual dispatch until an authorized resume clears it, and retains the case state and pinned policy. Every accepted state change records the previous state, next state, actor, reason, UTC time, and correlation identifier. The recovery tests cover races between authorization, pause or cancellation, opt-out, and execution.

The shared transition guard rejects attempts to restart terminal cases. Only pending, contact-ready, and waiting-for-response cases can return to automatic contact states. Cases awaiting review, scheduled cases, and escalations require an authorized staff decision or another linked reply. Recovery workers recheck eligibility inside the transaction after selecting the due item. A stale write or PostgreSQL serialization conflict leaves the losing worker eligible to retry from persisted state on its next pass.

## Data boundaries and integrity

| Records | Contract |
| --- | --- |
| Clinic, staff, and membership | Derive clinic scope and role from the active authenticated membership. Scope queries, joins, writes, and exports. Explicitly authorize the exceptional background and administrative operations that need wider reads. |
| Patient and consent | Enforce unique external identifiers within the clinic. Keep patient links clinic-scoped, accept contact channels only after validation, and retain the source and time of consent changes. |
| Follow-up and policy | Follow-ups link to patients and policy versions in their own clinic. Store due instant, owner, state, pause flag, and next action time. Use a version check to prevent lost case updates and index time-based work. Published policy revisions are immutable for cases pinned to them. |
| Recovery job, approval, and attempt | Use a unique scoped operation key. Persist the claim or a guarded transactional equivalent before execution. On failure or expiry, resume from durable state and reconcile the simulator result against the same operation key. Record attempt numbers and retry dates independently of outcome. |
| Reply and staff review | Enforce clinic-scoped uniqueness of external event IDs, retain unresolved linkage for review, and preserve the original suggestion and override history. Treat free text as untrusted input. |
| Task, appointment, and outcome | Link all records to the case and clinic. Prevent duplicates for the same escalation trigger and overlapping active bookings for a staff resource. Store one verified terminal disposition per case. Keep attendance separate from scheduling. |
| Audit and notification | Append actor, target, time, reason, correlation, and state change when applicable. Index case timelines and clinic audit queries. Persist actionable alerts with the triggering record and clinic for authorized drill-down. |

Use `[startsAt, endsAt)` UTC intervals for scheduling. Validate timezone conversion using the clinic timezone, require disambiguation when a local time repeats, and reject times that fall in a daylight-saving gap. For booking and rescheduling, conflict detection and the write share a database concurrency boundary. Apply and verify EF Core migrations against a new SQLite database before seeding. Verify provider-specific constraints separately before claiming PostgreSQL support.

## API surface

The demo uses the `/api` base and publishes a machine-readable OpenAPI contract. The browser sends a same-origin session cookie and the issued `X-Recall-CSRF` token on mutations. Route deprecations and contract-breaking changes require an explicit version transition. Apply stable ordering to paginated lists and return structured validation feedback.

| Operations | Contract |
| --- | --- |
| Sessions | `/api/auth/csrf`, login, `/api/session`, logout, and password operations establish or revoke staff authority. The server supplies capabilities and clinic context. |
| Patients and cases | `/api/patients` and `/api/cases` expose scoped queries and mutations. Case commands cover pause, resume, cancel, notes, contact, scheduling, and outcomes. Commands validate current state and body before writing. |
| Recovery and communications | `/api/recovery`, `/api/templates`, `/api/attempts`, and `/api/replies` expose the persisted queue, template preview, and reply triage. Record a review or assignment as an explicit command. |
| Operations | `/api/tasks`, `/api/appointments`, `/api/dashboard`, `/api/analytics`, and `/api/audit` serve scoped work and reporting. Use the same cohort and filters for charts and exports. |
| Configuration and integrations | `/api/staff`, `/api/policies`, `/api/settings`, `/api/integrations`, imports, exports, and `/api/evaluation` support scoped administration and synthetic test data. Adapter events verify credentials and event identity before persistence. |
| Health | `/health/live` reports process availability. `/health/ready` reports database and expected worker readiness and returns `503` when dependencies cannot serve traffic. |

Use `400` for invalid bodies or request tokens, `401` for unauthenticated access, `403` for disallowed operations, `404` for inaccessible record IDs, and `409` for a stale write or state conflict. Include a request identifier for correlation. Keep error content scoped to the caller and avoid free-text patient content in server diagnostics.

The approval dialog loads a draft from `GET /api/cases/{id}/contact-preview` and sends its digest with the contact command. Dispatch rechecks consent and the case's current eligibility and renders the same allowlisted template. A changed draft returns a conflict so staff can refresh and approve the new text. Retries with an existing operation key must match the recorded channel, simulation outcome, and preview if supplied.

The baseline classifier handles administrative replies and routes uncertain, unsupported, or multi-intent text to staff. The optional provider contract validates confidence, intent-to-action mappings, and explicitly stated dates. Missing, unavailable, or malformed provider results use the baseline. Conflicting or low-confidence suggestions require staff review. The benchmark measures the baseline independently of optional providers.

Unmatched responses stay in the inbox until staff confirm the patient and case. Coordinating staff can assign them for investigation before a match. Only a linked case can receive an approved action. A reported completion opens a verification task and requires a separate outcome decision. Assignment, linking, and review check for stale writes, and the decision and resulting case work commit together.

A policy preview evaluates pending, unpaused cases against the draft's lead time, attempt limit, clinic setting, consent, and contact details. It estimates the first action and the cumulative wait from the first to the last allowed attempt. Previewing performs no writes. Activation applies a new version to new cases. Existing cases keep their version when edited or recovered. On a failed final attempt, the pinned policy either escalates the case or creates a staff review task and stops automatic retries.

## Assumptions to verify

- Verify tenant scope and migration integrity with two synthetic clinics and two organizations during the platform and identity work.
- Verify contact, retry, and restart behavior using a controlled clock and failure injection during recovery development.
- Verify that retries and booking races preserve a single durable outcome with concurrent API calls during workflow and reliability testing.
- Use the discovery checklist to validate workflow assumptions and obtain the official competition materials before the rubric review.
