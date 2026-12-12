# Classifier evaluation

The `baseline-en-v1` classifier handles administrative reply intent. Staff review every suggestion before it can change a case. The [benchmark evidence](../evidence/demo/classifier-results.json) contains 100 synthetic English replies, with 10 examples for each of the 10 intent labels. R12, R13, R29.

| Measure | Result |
| --- | --- |
| Exact intent matches | 90 of 100 |
| Escalation agreement | 93 of 100 |
| False escalation suggestions | 7 |
| Missed escalation suggestions | 0 |

An escalation is expected for the ambiguous, unrecognized, question, and declined labels. Opt-out follows its own staff review path. The JSON includes per-class precision and recall, the confusion matrix, and each fixture's expected and actual labels. Ten intent mismatches include three cases where the assigned escalation decision still matched the fixture.

To reproduce the results, start the synthetic demo as described in the [README](../README.md), sign in as synthetic staff, and open **Evaluation Lab**. The local `scripts/test-browser.ps1` suite requests the report twice and compares both responses with the committed JSON. It also checks a stated calendar date, an unsupported-language reply, and a competing-intent reply.

These measurements describe the fixture and the deterministic baseline. Optional providers use the same staff review contract. The validator falls back to the baseline for missing or invalid replies and routes uncertain or conflicting suggestions to staff. The synthetic demo ships with the baseline enabled. On December 12, 2026, the installed LM Studio CLI pointed to a missing executable and could not enumerate local models. The local model comparison remains unmeasured.
