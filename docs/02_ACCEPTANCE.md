# Product acceptance criteria

The [traceability matrix](PRODUCT_REQUIREMENTS.md) defines the release scope. These criteria specify the synthetic checks required to verify it. Each result needs a reproducible fixture and a recorded outcome in the [test evidence](../evidence/TEST_EVIDENCE.md).

## Staff authority and tenant scope

| Role | Allowed scope |
| --- | --- |
| System administrator | Manage platform configuration and authorized clinic access. Patient and case actions require an assigned clinic and the corresponding permission. |
| Clinic administrator | Manage staff, defaults, integrations, policies, and approved exports within the clinic. Coordinate, schedule, and verify outcomes within the clinic. |
| Clinical reviewer | Review replies, route cases, record clinical escalations, and verify outcomes within the clinic. |
| Coordinator | Maintain the patient register and active cases. Approve eligible simulated contact, review replies, route work, and arrange scheduling. |
| Front desk | View scheduling context and handle appointments or callbacks within the clinic. |
| Read-only analyst | View authorized aggregates and any explicitly permitted aggregate exports. |

Verify access with a signed-out request, an authenticated permitted role, an authenticated denied role, and a second clinic. Use a second organization for tenancy checks. Check lookup, mutation, list, and export paths whenever applicable. Clinic assignment and role come from the authenticated identity. A denied, invalid, or conflicting request must leave operational data unchanged. Sensitive mutations require an attributable audit record for success.

## Identity and patient operations

| ID | Acceptance criteria |
| --- | --- |
| R01 | Sign in with an enabled synthetic account and sign out. Change a password using the current password. Reject an invalid password, disabled user, expired session, and reuse of a revoked session. Complete an authorized demo reset and verify the prior password and sessions are invalidated. |
| R02 | Exercise every role at its permitted boundary and across a separate clinic and organization. Request a known out-of-scope record by ID and assert that access denial reveals no record contents. Check that a restricted user cannot elevate their own role. |
| R03 | Use two clinics with distinct timezones and operational defaults. Authorized administrators can read and update scoped settings. Records, defaults, and local calendar displays resolve against the active clinic. Reject an invalid timezone and out-of-scope update. |
| R04 | Create and edit a synthetic patient, then search and paginate stable results. Reject malformed data and duplicates under the defined clinic scope. Record changes to consent and channel preferences with actor and time. Verify another clinic can hold the same external identifier independently. |
| R05 | Create each supported follow-up category with a valid due instant, priority, and authorized owner. Reassign within the clinic, pause, resume, and cancel with attributable history. Reject invalid dates, a foreign-clinic owner, and actions against terminal cases. |
| R06 | Display persisted case state, notes, tasks, owner, and outcome. Exercise every allowed transition and a representative denial for each source state. Verify a stale write cannot overwrite the current state and a refreshed browser shows the saved state. |

## Recovery, communications, and review

| ID | Acceptance criteria |
| --- | --- |
| R07 | With a controlled clock, leave future cases untouched and process newly eligible cases under their pinned policy. Competing workers create one durable action. Restart recovers unfinished work, and a pause or cancellation prevents new processing. |
| R08 | Book a free slot and reject overlapping bookings for the same staff resource, including concurrent requests. Check clinic-local display, daylight-saving gaps and ambiguous times, adjacent slots, and invalid durations. |
| R09 | Preview and approve simulated SMS and email and record a manual contact. Verify approval scope, recorded attempts, simulator delivery and failure, duplicate suppression, and audit records. Withdraw consent after approval and verify dispatch is suppressed. |
| R10 | Save and preview a template with allowlisted variables. Reject unknown variables, unavailable substitutions, and invalid content or lengths. Verify the saved preview matches the content used by the simulator for the same patient and case. |
| R11 | Ingest a correlated reply once, route unresolved linkage for review, and exercise inbox filtering, assignment, annotation, acceptance, and override. Require an authorized reviewer or coordinator as configured by role, and persist the override reason and time. |
| R12 | Produce category, confidence, explicit date when present, review eligibility, and explanation for the labeled synthetic corpus. Cover English administrative replies, typos, ambiguous or multi-intent text, and unsupported-language examples. Report per-class precision and recall, confusion matrix, and missed escalations. Route uncertain or escalation-sensitive replies to staff review. |
| R13 | Verify the deterministic provider with the common result contract. On absent, unavailable, or malformed optional-provider output, use the validated fallback or route to review. An optional local model comparison requires measured results for the same corpus and documented provider version. |
| R14 | Advance a controlled clock through bounded retries after a simulated transient failure. Verify success without duplicate delivery, persisted next-attempt time across restart, exhausted-attempt retention, and suppression after pause, case closure, or consent withdrawal. |

## Staff work and verified recovery

| ID | Acceptance criteria |
| --- | --- |
| R15 | Open an eligible escalation with priority, owner, due time, and source. Repeat its trigger without creating a duplicate. Reassign and resolve it with staff attribution and a reason. Verify aging and scope in the browser. |
| R16 | Create or view a work item in case context, reassign, annotate, and resolve it. Reject foreign-clinic ownership and unauthorized mutation. Verify due-time aging and persisted workload after refresh. |
| R17 | Book and reschedule an appointment or callback from a reviewed reply. Reject a conflict and retain the original slot if rescheduling fails. Record attendance or callback status and confirm calendar and case history reconcile. |
| R18 | Delivery, acknowledgement, patient-reported completion, and appointment scheduling each leave the verified recovery count unchanged. A clinical reviewer or authorized administrator verifies a qualifying outcome with an evidence reference or reason, verification source, reviewer ID, and timestamp. Reject unauthorized, missing-evidence, and duplicate closure requests. Preserve unsuccessful disposition separately from recovery. |
| R19 | Compare the patient timeline against saved follow-up, communication, reply, scheduling, and outcome events. Verify ordering, attribution, and role-based visibility. Request the same patient history from an unauthorized clinic and confirm access is denied. |

## Operations and administration

| ID | Acceptance criteria |
| --- | --- |
| R20 | Reconcile Command Center counts and drill-downs with a known fixture. Modify an eligible case and verify the resulting queue and workload change after refresh. Check keyboard navigation and loading, error, and empty states. |
| R21 | Reconcile chart, funnel, workload, outcome, and authorized export counts against a fixed fixture and matching date and clinic filters. Define the overdue cohort before calculating recovery, report a zero denominator predictably, and verify each stage counts its own persisted records. |
| R22 | Preview a policy draft on synthetic cases with no operational mutations. Reject invalid bounds or actions. Activate a new version and verify new cases use it while active cases retain their pinned version. Resolve the governing policy from case history. |
| R23 | Trace a synthetic case from creation through outcome using persisted actor, action, target, UTC time, change, reason, and correlation as applicable. Deny unauthorized reads and application-level mutation of audit entries. |
| R24 | Exercise synthetic EHR/HMIS, communication, and calendar or scheduling adapters through their intended application entry points. Verify settings and health render accurately, adapter errors remain observable, and all simulated modes are labeled. |
| R25 | Preview valid and invalid synthetic CSV files. Report row errors and duplicates, require permission to apply or export, and suppress disallowed formula-style values in exports. Re-import the same rows and verify no duplicates or unintended updates arise. |
| R26 | Load the versioned OpenAPI contract in a fresh setup. Exercise scoped adapter authentication and rejection of malformed or out-of-scope events. Submit a duplicate inbound event and verify it creates a single result. |
| R27 | Save valid clinic defaults and simulator settings as an administrator. Reject invalid or unsafe values, deny unauthorized mutation, and verify config, audit history, and subsequent behavior after refresh. |
| R28 | Generate overdue work, a failed job, and a reply requiring review. Verify the intended roles see scoped persisted alerts, can navigate to the source, and can perform supported acknowledgement actions. Check for duplicate suppression. |
| R29 | Reset and execute at least 100 varied synthetic follow-up scenarios. Match each run to the fixture and provider version and record expected versus actual outcomes. Repeat the same labeled classifier run and compare results. |
| R30 | Verify liveness, dependency readiness, and worker health at startup. Simulate a worker interruption and a retained failure. Observe degraded status, recovery, and visible operational alerts with a fresh synthetic database. |

## Recovery metric fixture

Use four distinct cases from the same overdue cohort. Record simulated delivery on one, acknowledgement on a second, an appointment on a third, and staff-verified completion on the fourth. The overdue denominator is four and the verified recovery numerator is one. Adding a second attempt to a case changes the attempt count only. Include cases from another clinic and outside the selected cohort window to verify filter isolation. Retain the exact fixture and clock with the eventual test result.
