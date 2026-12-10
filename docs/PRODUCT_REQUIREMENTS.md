# Product requirements and traceability

Prompt 00 establishes the scope and initial requirement IDs. The [detailed acceptance criteria](02_ACCEPTANCE.md) define permissions, validation, failure behavior, and verification for R01–R30. Record implementation paths, test names, and outcomes against each ID as work lands. Each requirement remains planned until its checks are recorded.

## Working scope

| ID | Module and expected behavior | Planned acceptance check | Prompt |
| --- | --- | --- | --- |
| R01 | Authentication and accounts. Staff sign in, sign out, change passwords, and use a demo-appropriate reset flow. | API and browser checks cover sign-in, sign-out, reset, disabled accounts, and session invalidation. | 05 |
| R02 | Roles and permissions. Six staff roles govern access, approvals, exports, and administration. | API tests compare allowed and denied actions for each role and reject cross-organization reads and writes. | 05 |
| R03 | Organization and clinic configuration. Staff work within authorized clinic data, timezone, and operational defaults. | Create two synthetic clinics and verify scoped reads, writes, settings, and timezone behavior. | 05, 13 |
| R04 | Patients. Create, edit, search, filter, and page through records with scoped duplicate checks, contact preferences, and consent. | Browser patient entry and search plus API checks for invalid input, duplicates, and consent history. | 06 |
| R05 | Follow-ups. Create and categorize cases with a due time, priority, and owner, then reassign, pause, resume, or cancel within policy. | Unit and browser checks cover each mutation, supported category, and attributable state history. | 06 |
| R06 | Case lifecycle. Staff can see the case state, notes, tasks, ownership, and resolution, with guarded transitions. | Transition table tests and a browser walkthrough show the case details updating after actions. | 06–12 |
| R07 | Recovery engine. Detect eligible cases, select a versioned policy action, persist execution, and recover jobs after restart. | Controlled-clock tests cover due and overdue detection. Integration tests cover concurrent workers, duplicate jobs, restart, and cancellation during processing. | 07 |
| R08 | Scheduling engine. Validate timezones, availability, dates, and staff conflicts. | Schedule overlapping and non-overlapping requests and exercise the clinic timezone and daylight-saving boundaries. | 12 |
| R09 | Communication center. Review and record simulated SMS and email, manual contact, approval, failure, and attempt history. | Browser approval flow and API tests verify simulation status, consent, failed delivery, duplicate suppression, and authorization. | 08 |
| R10 | Templates. Configure safe variables, preview resolved content, and validate inputs before use. | Unit tests cover rendering and missing values. A staff browser test previews and saves an allowed template. | 08 |
| R11 | Inbox. Ingest and correlate replies. Staff can filter, assign, review, override, annotate, and route cases. | End-to-end reply ingestion tests cover duplicates, uncertain linkage, assignment, and audited overrides. | 09–10 |
| R12 | Classification. Produce structured categories, confidence, intent, explicitly supplied dates, review eligibility, and an explanation. | Evaluate a labeled synthetic corpus with per-class precision and recall, confusion matrix, and escalation errors. | 09 |
| R13 | AI decision support. Use a baseline provider and a validated optional local provider through the same review and policy controls. | Provider contract tests cover malformed output and fallback. Run a comparison only when the local provider is available. | 09 |
| R14 | Retry management. Bound attempts, persist next-attempt time, apply backoff, and track permanent failures. | Controlled-clock tests exercise success after a transient failure, exhausted attempts, and disabled or paused cases. | 07–08 |
| R15 | Escalations. Route eligible exceptions to staff with a priority, owner, due time, history, and resolution. | Browser and API tests cover escalation rules, staff reassignment, due-date aging, and duplicate suppression. | 11 |
| R16 | Staff tasks. Assign, reassign, track aging, annotate, and resolve work in case context. | Exercise task updates from the board and validate permissions, workload counts, and audit events. | 11 |
| R17 | Appointments and callbacks. Book, reschedule, and track attendance or callback status in a staff calendar. | Browser walkthrough schedules a reviewed reply, handles a conflict, and records the resulting status. | 12 |
| R18 | Outcome verification. Capture outcome type, evidence, source, authorized reviewer, and timestamp before closure. | Verify closure guards after delivery, acknowledgement, patient-reported completion, and scheduling. Close using staff-verified evidence. | 12 |
| R19 | Patient timeline. Present history of case changes, outreach, responses, scheduling, and outcomes under role and clinic scope. | Compare timeline entries with the same scenario's persisted events and validate masking and access. | 06, 13, 17 |
| R20 | Command Center. Show live work, alerts, and workload based on persisted activity, with actionable drill-downs. | Browser checks confirm drill-downs, keyboard use, and status changes after a recorded case mutation. | 13–14 |
| R21 | Analytics and reporting. Support filters, trends, recovery funnel, outcomes, workload, and authorized exports. | Check counts and denominators against a fixed synthetic dataset and reconcile UI with exports. | 14 |
| R22 | Workflow policies. Configure rules and retries, validate and simulate drafts, activate versions, and preserve running case policy references. | Run a synthetic policy preview, reject invalid settings, and prove new and in-flight cases keep the expected version. | 15 |
| R23 | Audit history. Persist actor, action, target, timestamp, state change, reason, and correlation when applicable. | Verify trace continuity from initiation to closure and ordinary-user denial for audit modification. | 17 |
| R24 | Integration Center. Show adapter mode, health, and integration settings for synthetic EHR/HMIS, communications, calendar, and scheduling. | Contract tests exercise each local adapter and the UI explicitly identifies its operating mode. | 16 |
| R25 | CSV import and export. Preview patient and follow-up imports, find duplicates, report row errors, and enforce export authorization. | Integration checks cover valid files, invalid rows, spreadsheet formula handling, repeated import, and scoped export. | 16 |
| R26 | API management. Publish OpenAPI and webhook contracts, apply credential scope where needed, and reject invalid or duplicate inbound events. | Verify the contract on a fresh setup and exercise the synthetic adapter's authentication and idempotency checks. | 04, 16 |
| R27 | System settings. Manage clinic defaults, communication behavior, and system configuration with role-based access and audit. | An administrator saves valid settings. Tests reject unsafe settings and unauthorized updates. | 13, 16–17 |
| R28 | Notifications. Persist actionable in-app alerts for failures, overdue work, and review items. | Generate each trigger in a synthetic clinic and confirm role/clinic scoping and navigation to its source. | 13, 17 |
| R29 | Evaluation Lab. Run labeled scenarios and classifier benchmarks with reset, traceability, and reproducible results. | Reset and execute at least 100 varied follow-up scenarios. Verify repeatable classifier results for the same fixture and version. | 09, 20 |
| R30 | System health. Expose app, database, and worker status, failed jobs, and operational alerts. | Verify startup, health/readiness, failed-job retention, and recovery after a simulated interruption. | 04, 17, 21–22 |

Working scope includes the simulator and its operational screens. Advanced scope includes model comparison when hardware supports it, and constrained policy previews and integration credential tooling where required. Optional extensions are evaluated during discovery. Vendor credentials, interoperability validation, live messaging, and clinical deployment are production integration dependencies.

## User-facing coverage

Login, Command Center, Patient Directory and Profile, Follow-up Work Queue and Details, Recovery Automation, Communication Center, Response Inbox, Escalation Center, Task Management, Scheduling, Analytics, Workflow Policies, User Management, Integration Center, Audit Center, Evaluation Lab, and System Settings.

Operational screens must support relevant search, filtering, pagination, validation, confirmation of sensitive actions, accessible keyboard navigation, and loading, empty, and error states. An increase in attempts or responses must be reflected only in the corresponding metrics. A scheduled appointment with no verified attendance remains distinguishable from a completed follow-up.
