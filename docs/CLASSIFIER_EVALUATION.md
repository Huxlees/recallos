# Classifier evaluation

The `baseline-en-v1` classifier handles administrative reply intent. Staff review every suggestion before it can change a case. The [benchmark JSON](../evidence/demo/classifier-results.json) contains 100 synthetic English replies, with 10 examples per intent. R12, R13, R29.

## Headline results and limitations

| Measure | Result |
| --- | --- |
| Exact intent matches | 90 of 100 |
| Exact intent mismatches | 10 of 100 |
| Macro F1 | 91.3% |
| Escalation agreement | 93 of 100 |
| False escalation suggestions | 7 |
| Missed escalation suggestions | 0 |

All 10 intent mismatches were predicted as **Unrecognized**. Three expected intents already called for escalation, so their escalation decisions still agreed. The other seven became false escalation suggestions. The expected escalation labels are Ambiguous, Unrecognized, Question, and Declined. OptOut follows its own staff review path.

The fixture is small, balanced, and synthetic. It does not estimate accuracy in real clinics, multilingual performance, or the rate of missed escalations in actual traffic. A supported local-model runtime was unavailable in the recorded comparison attempt. The results describe the deterministic baseline.

## Per-class results

Macro F1 is the arithmetic mean of the ten unrounded class F1 scores. Each class F1 is the harmonic mean of its precision and recall. Displayed percentages are rounded to one decimal place where needed.

| Intent | Support | Precision | Recall | F1 |
| --- | ---: | ---: | ---: | ---: |
| Acknowledged | 10 | 100% | 80% | 88.9% |
| Callback | 10 | 100% | 90% | 94.7% |
| Reschedule | 10 | 100% | 90% | 94.7% |
| UnableToAttend | 10 | 100% | 90% | 94.7% |
| ReportsCompleted | 10 | 100% | 90% | 94.7% |
| Question | 10 | 100% | 90% | 94.7% |
| Declined | 10 | 100% | 90% | 94.7% |
| OptOut | 10 | 100% | 90% | 94.7% |
| Ambiguous | 10 | 100% | 90% | 94.7% |
| Unrecognized | 10 | 50% | 100% | 66.7% |

## Confusion matrix

Rows are expected intents. Columns are predicted intents. Cells are counts.

| Expected | Acknowledged | Callback | Reschedule | UnableToAttend | ReportsCompleted | Question | Declined | OptOut | Ambiguous | Unrecognized |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Acknowledged | 8 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 2 |
| Callback | 0 | 9 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| Reschedule | 0 | 0 | 9 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| UnableToAttend | 0 | 0 | 0 | 9 | 0 | 0 | 0 | 0 | 0 | 1 |
| ReportsCompleted | 0 | 0 | 0 | 0 | 9 | 0 | 0 | 0 | 0 | 1 |
| Question | 0 | 0 | 0 | 0 | 0 | 9 | 0 | 0 | 0 | 1 |
| Declined | 0 | 0 | 0 | 0 | 0 | 0 | 9 | 0 | 0 | 1 |
| OptOut | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 9 | 0 | 1 |
| Ambiguous | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 9 | 1 |
| Unrecognized | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 10 |

## Reproduce

Start the demo as described in the [README](../README.md), sign in as synthetic staff, and open **Evaluation Lab**. The browser test compares two live benchmark responses with the committed JSON and checks the displayed metrics. It also exercises an explicit date, an unsupported-language reply, and a competing-intent reply. [Evaluation browser test](../web/e2e/evaluation.spec.ts)

The optional provider uses the same staff review contract. The validator falls back to the baseline for missing or invalid output and routes uncertain or conflicting suggestions to staff.
