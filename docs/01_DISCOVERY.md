# Product discovery

## Evidence and assumptions

Delayed follow-up of outpatient test results and referrals is an established patient-safety problem. Operationally, a result or referral can be sent, received, acknowledged, and still need an accountable next action. [AHRQ diagnostic safety issue brief](https://www.ahrq.gov/diagnostic-safety/resources/issue-briefs/dxsafety-current-state3.html) · [Ambulatory test-result systematic review](https://pubmed.ncbi.nlm.nih.gov/22183961/)

The proposed primary customer is a small outpatient clinic with a shared follow-up queue and a coordinator. Ownership ambiguity, inconsistent retry cadence, and lack of an auditable outcome are product hypotheses. A clinic administrator is the tentative adoption owner. The competition identity, local market demand, preferred message channels, and staff capacity are unverified.

Compare workflow coverage across EHR worklists, scheduling and reminder systems, spreadsheets, and internal task boards. Gather vendor documentation or direct observation for assignment, consent, response handling, escalation, verified closure, export, permissions, and implementation cost. Record the source and date for each comparison.

## Personas and jobs

| Persona | Operational job |
| --- | --- |
| Clinic administrator | See open work, manage policy and staff access, and reduce duplicate outreach. |
| Patient coordinator | Find overdue work, confirm context, coordinate attempts, and own the next action. |
| Clinical reviewer | Resolve escalated questions and verify outcomes against source evidence. |
| Front desk staff | Book or move a callback or appointment, resolve conflicts, and communicate status. |
| Read-only analyst | Reconcile trends, workload, and case resolution against consistent definitions. |

## User stories and synthetic scenarios

| User story | Operational scenarios |
| --- | --- |
| Coordinator finds pending cases | 01 Search work queue. 02 Filter overdue by owner. |
| Coordinator registers a patient | 03 Add consented patient. 04 Detect a repeated external identifier. |
| Coordinator creates follow-up work | 05 Add post-consultation work. 06 Register a diagnostic follow-up. |
| Coordinator rebalances ownership | 07 Transfer referral to another staff member. |
| Coordinator pauses unsuited outreach | 08 Pause and resume an active case. |
| Administrator configures recovery | 09 Preview a faster callback policy. 10 Activate a new version. |
| Coordinator approves intended contact | 11 Check the rendered SMS preview and submit to the simulator. |
| Coordinator reviews inbound requests | 12 Route callback reply. 13 Route reschedule reply. |
| Coordinator handles a preference change | 14 Accept an opt-out and suppress additional automated contact. |
| Reviewer handles ambiguous replies | 15 Override the suggested intent with an explanation. |
| Coordinator escalates a stalled case | 16 Assign a non-response to the staff task board. |
| Front desk staff books available time | 17 Book a callback. |
| Front desk staff moves a visit | 18 Reschedule an appointment with availability checks. |
| Reviewer documents a verified outcome | 19 Close using authorized evidence and view audit history. |
| Analyst checks recovery reporting | 20 Reconcile dashboard results with a filtered export. |

Failure scenarios include duplicate inbound events, wrong patient match, invalid contact, missing consent, opt-out during processing, failed delivery, worker interruption, simultaneous dispatch, overlapping scheduling, and attempted cross-clinic access.

## Validation questions

1. Who owns an open item when its original assignee is unavailable?
2. Which follow-up categories belong in a shared queue?
3. What case age triggers escalation?
4. How do staff record converted appointments and verified attendance today?
5. What evidence is acceptable for callback completion?
6. Which contact preferences must be checked at dispatch?
7. When should staff approve a suggested reminder?
8. Which reply languages and cases need human review?
9. How do people detect double booking and duplicate outreach?
10. Which reports and audit details are needed, and who can access them?

## Measures

Capture overdue recovery as verified recoveries divided by the overdue cohort in a stated window. Track time from eligibility to first attempt, time from reply to staff review, retry exhaustion, duplicate suppression, and the verified proportion of claimed outcomes. Measure case and attempt counts separately. Synthetic baselines come from known seed fixtures. Proposed acceptance criteria are zero duplicate dispatches in concurrency and restart fixtures, and evidence for every verified closure. Numeric operational improvements require a clinical baseline and validation.

## Discovery evidence checklist

| Evidence | Validation step |
| --- | --- |
| Workflow and role assumptions | Ask a coordinator and clinic administrator to walk through the synthetic cases for ownership, consent, and escalation (R02–R07, R09, R15). |
| Verified outcomes and metrics | Ask a clinical reviewer and analyst to reconcile appointment, acknowledgement, and verified closure records and compare them with reporting (R17–R21). |
| Comparable products | Record dated sources for representative worklists, reminder systems, and operational trackers using the workflow dimensions above. |
| Judging and organizer materials | The product owner supplied five weighted criteria for the [Prompt 26 review](RUBRIC_REVIEW.md). Confirm the event identity, deadline, and artifact requirements before submission. |

Interviews and workflow observation remain open. The [judging review](RUBRIC_REVIEW.md) compares two documented workflows. Publish only synthetic examples and evidence approved for the challenge.
