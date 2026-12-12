# Synthetic recovery scenarios

The Aster demo seeds 100 patients and a follow-up for each. The fixture varies case category, due time, priority, communication channel, and consent. The Evaluation Lab has a separate set of 100 labeled replies for `baseline-en-v1`.

The [recovery test](../tests/RecallOS.Tests/RecoveryTests.cs) uses the demo case generator with a fixed clock and the local communication adapter. It advances past all due times, checks the expected state for every synthetic identifier, and exercises additional outcomes in the cases eligible for contact. Apply the patterns in order. The five cases with recorded consent withheld take the first path.

| Fixture path | Cases | Expected persisted result |
| --- | --- | --- |
| Consent withheld | 5 | Escalation with no attempt |
| Contact without reply | 16 | One receipt and an awaiting-response case |
| Delivery failure | 16 | One simulated failure and a scheduled retry |
| Acknowledgement | 16 | Staff-reviewed reply and no verified outcome |
| Callback | 16 | Staff-reviewed callback request and one scheduled booking |
| Reported completion | 15 | Staff-reviewed reply followed by a separate verified outcome with evidence |
| Opt-out | 16 | Staff confirms the response, turns off consent, and escalates for follow-up |

Every attempted contact is replayed with the same operation key. The expected totals are 79 attempts, 16 callbacks, and 15 verified outcomes. The fixture runs locally and uses synthetic records throughout.

```powershell
dotnet test tests/RecallOS.Tests/RecallOS.Tests.csproj --filter "FullyQualifiedName~RecoveryExercisesAllOneHundredSyntheticCases"
```

Reset in **Evaluation lab** and follow the [demo walkthrough](DEMO_GUIDE.md) to reproduce the lifecycle through the browser. [Classifier evaluation](CLASSIFIER_EVALUATION.md)
