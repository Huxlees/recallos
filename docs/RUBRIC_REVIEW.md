# Judging review

The product owner provided the five criteria and their point weights on December 13, 2026. The weights total 100. This review maps each criterion to evidence a judge can inspect. The event name, deadline, and submission instructions are still unconfirmed.

| Criterion | Points | What a judge can verify |
| --- | ---: | --- |
| Lifecycle Coverage and Depth | 30 | Follow the project from discovery and acceptance through design, implementation, reliability testing, and delivery across 28 checkpoints. In the app, follow an overdue case through policy selection, consent-aware simulated contact, staff review, scheduling or escalation, and attributable closure. Verify retry after restart and replay protection. R06–R19, R29–R30. [Roadmap](IMPLEMENTATION_ROADMAP.md) · [Implementation log](../evidence/IMPLEMENTATION_LOG.md) · [Demo](DEMO_GUIDE.md) · [Restart evidence](RESTART_AND_LATENCY.md) |
| Codex Capability Use and Fit | 25 | Trace how Codex used repository instructions, shell and test feedback, Git checkpoints, and a maintained execution prompt. The usage log connects these capabilities to specific changes, follow-up checks, and product-owner decisions. [Codex usage](../evidence/CODEX_USAGE_LOG.md) · [Execution prompt](EXECUTION_PROMPT.md) |
| Model and Reasoning-Effort Discipline | 20 | Review the recorded choices to use deterministic commands for mechanical checks, focused diagnosis for repeatable failures, and cross-provider validation for transactional behavior. The usage log describes the evidence available for Codex settings. In the app, reproduce the baseline evaluation and inspect the optional provider's validation and fallback contract. R12–R13, R29. [Codex usage](../evidence/CODEX_USAGE_LOG.md#model-and-reasoning-effort) · [Classifier evaluation](CLASSIFIER_EVALUATION.md) |
| Working Result and Engineering Craft | 15 | Start the Windows bundle or build from source. Sign in to the 100-case synthetic clinic, exercise role and tenant boundaries, and reconcile the persisted metrics. Inspect the 42 xUnit, 3 Vitest, and 30 Playwright tests per database, plus the Docker build and restore evidence. R01–R30. [Test results](../evidence/TEST_EVIDENCE.md) · [Requirements audit](RELEASE_AUDIT.md) · [Package](SUBMISSION_PACKAGE.md) |
| Problem Worth Solving and Originality | 10 | Inspect why missed follow-ups stay actionable and how an authorized, evidence-backed outcome changes the recovery count. Delivery, acknowledgement, and booking each have independent records. Compare the example workflows below. R18, R21, R23. [Discovery](01_DISCOVERY.md) · [Reporting](REPORTING.md) · [Analytics test](../web/e2e/analytics.spec.ts) |

## Problem and differentiation

Missed ambulatory test-result follow-up is a documented patient-safety problem. RecallOS focuses on the operational work after a follow-up becomes due. Its demo combines a clinic-specific recovery policy, consent-aware outreach, review of uncertain replies, and a staff-verified outcome. The reporting fixture shows one verified recovery out of four overdue cases and reconciles intermediate activity separately. [Ambulatory systematic review](https://pubmed.ncbi.nlm.nih.gov/22183961/) · [Reporting fixture](REPORTING.md)

NHS e-RS documents worklists for referrals and requests for specialist advice, including unbooked and returned referrals. Phreesia documents automated reminders and direct patient confirmation or rescheduling for scheduled visits. These examples show overlap in tracking and contact. RecallOS demonstrates the path from an overdue case across several follow-up categories to a staff decision with evidence, using one synthetic dataset. This comparison covers the cited workflows. [NHS e-RS worklists](https://digital.nhs.uk/services/e-referral-service/document-library/referring-a-patient) · [Phreesia appointment reminders](https://www.phreesia.com/patient-appointment-reminders/) · [RecallOS scenarios](DEMO_SCENARIOS.md)

## Five priorities

1. Show both a successful recovery and an ambiguous or failed case in the judging walkthrough. End each path with the persisted queue state and audit trail. [Demo guide](DEMO_GUIDE.md)
2. Preserve the Codex failure, correction, and rerun examples in the evidence and record verified model and effort settings at future checkpoints. [Codex usage](../evidence/CODEX_USAGE_LOG.md)
3. Expand reply evaluation with an independently labeled synthetic set. Measure false escalation and missed review separately, and compare an optional local model if a supported runtime is available. [Classifier evaluation](CLASSIFIER_EVALUATION.md)
4. Rehearse the extracted ZIP on a fresh Windows account and have a second reviewer reconcile the outcome and reporting fixture. [Package and verification](SUBMISSION_PACKAGE.md)
5. Review the workflow with clinic staff using synthetic cases to test handoffs, evidence requirements, and reporting assumptions. [Discovery checklist](01_DISCOVERY.md)

The evidence establishes behavior on synthetic cases. Clinic adoption, real-world outcome improvements, and performance of an actual optional local model remain unmeasured.
