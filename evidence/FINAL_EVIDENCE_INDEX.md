# Delivery evidence

RecallOS demonstrates the outpatient recovery workflow from due detection through local outreach, reply review, scheduling or escalation, and staff-verified disposition.

| Item | Evidence |
| --- | --- |
| Product and scope | [Discovery](../docs/01_DISCOVERY.md), [charter](../docs/PROJECT_CHARTER.md), [requirements](../docs/PRODUCT_REQUIREMENTS.md), and [acceptance criteria](../docs/02_ACCEPTANCE.md) |
| Architecture and design | [Architecture](../docs/ARCHITECTURE.md), [workflow contracts](../docs/03_WORKFLOW_CONTRACTS.md), and [decisions](../docs/DECISIONS.md) |
| Codex and adaptations | [Usage](CODEX_USAGE_LOG.md), [execution prompt](../docs/EXECUTION_PROMPT.md), and [implementation log](IMPLEMENTATION_LOG.md) |
| QA | [Reproduction commands](../docs/QA.md) and [test results](TEST_EVIDENCE.md) |
| Evaluation | [100 follow-up scenarios](../docs/DEMO_SCENARIOS.md), [classifier evaluation](../docs/CLASSIFIER_EVALUATION.md), and [benchmark output](demo/classifier-results.json) |
| Demo screenshots | [Command Center after the walkthrough](demo/command-center.png) and [staff-verified appointment disposition](demo/verified-outcome.png) |
| Security | [Review and remediation](../docs/SECURITY_REVIEW.md) |
| Release scope | [Requirements audit](../docs/RELEASE_AUDIT.md) |
| Judging | [Five weighted criteria, evidence, and priorities](../docs/RUBRIC_REVIEW.md) |
| Submission package | [Reviewer walkthrough, archive contents, and integrity checks](../docs/SUBMISSION_PACKAGE.md) |
| Run and recover | [Demo guide](../docs/DEMO_GUIDE.md), [container restore](../docs/CONTAINER_SETUP.md), and [restart and latency evidence](../docs/RESTART_AND_LATENCY.md) |

The classifier results apply to the labeled synthetic fixture and baseline provider. The screenshots use a fresh synthetic clinic and show an appointment disposition. The judging review uses the five weighted criteria supplied by the product owner.

```powershell
$env:RECALLOS_CAPTURE_DIR = Join-Path (Get-Location).Path '.run/evidence-capture'
pwsh -File scripts/test-browser.ps1 -TestName 'staff can verify a case after simulated outreach and a reply'
```
