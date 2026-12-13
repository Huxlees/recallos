# Codex usage log

Capture which outputs Codex produced and which scope and release decisions the product owner made. Record a model or configuration only when verified, and record approvals only when provided.

| Date | Prompt | Codex contribution | Product-owner direction and approval | Artifacts |
| --- | --- | --- | --- | --- |
| 2026-12-10 | 00 | Read the shared brief, inspected the workspace and toolchain, and drafted the project and verification plan. | The user asked for a plan based on the shared brief and authorized autonomous local implementation. The user also requested a separate push and remark for each stage. | [Planning baseline](../docs/00_START_HERE.md) · [Git checkpoint procedure](../docs/EXECUTION_PROMPT.md#git-checkpoints-for-the-challenge) |
| 2026-12-11 to 2026-12-12 | 01–25 | Built and tested the application, investigated failures, updated the execution prompt and evidence, and published the numbered checkpoints as the network allowed. | Local implementation and repository checkpoint pushes were authorized. Scope covers a synthetic application and local delivery package. | [Implementation log](IMPLEMENTATION_LOG.md) · [Test evidence](TEST_EVIDENCE.md) · [Evidence index](FINAL_EVIDENCE_INDEX.md) |
| 2026-12-12 to 2026-12-13 | 26–27 | Reviewed the candidate, built source and Windows archives, launched the extracted build, and added file and offline link verification after finding missing test references. | Deployment, release publication, and contest submission require separate approval. | [Judging review](../docs/RUBRIC_REVIEW.md) · [Package checks](../docs/SUBMISSION_PACKAGE.md) |
| 2026-12-13 | 26 follow-up | Mapped all five weighted criteria to source, runtime, and verification evidence. Added the reasoning-effort evidence below. | The product owner supplied the five judging criteria and their weights. | [Criteria and evidence](../docs/RUBRIC_REVIEW.md) |

## Model and reasoning effort

The repository records task scope, observed failures, changes, and rerun results. A per-checkpoint record of Codex model IDs and configured reasoning-effort settings is unavailable for the original build. The examples below document decisions about how far to investigate. They provide no measured comparison of Codex configurations or token savings.

| Case | Decision and observed result |
| --- | --- |
| Routine evidence checks | Used Git revision comparisons, archive hashes, a manifest, and link checks to verify the package. An older archive failed the new link check, which demonstrated why the offline references had to ship. [Package checks](../docs/SUBMISSION_PACKAGE.md) |
| Browser failure | A delayed patient-options request exposed a submission race. The case form now waits for a valid selection. The isolated PostgreSQL rerun passed. [Test evidence](TEST_EVIDENCE.md) |
| Transaction and restart failure modes | A PostgreSQL concurrency failure required diagnosis of the wrapped database error and a fresh provider rerun. A separate test stopped and restarted a process with durable work queued, then verified one retry. [Implementation log](IMPLEMENTATION_LOG.md) · [Restart evidence](../docs/RESTART_AND_LATENCY.md) |
| Application classifier choice | The local build uses a deterministic baseline for administrative intent, with staff review and a validated optional provider. The 100-reply benchmark and provider failure checks are reproducible. The local model runtime could not start, so the evidence covers the baseline and fallback contract. [Evaluation](../docs/CLASSIFIER_EVALUATION.md) |

For future work, record the selected Codex model and effort from a verified configuration source when available. Capture the decision that justified the setting, the check that confirmed the outcome, and the trigger for investigating further. [Execution prompt](../docs/EXECUTION_PROMPT.md)
