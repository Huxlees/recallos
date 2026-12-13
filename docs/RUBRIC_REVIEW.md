# Judging review

The shared RecallOS brief and project charter define the criteria used for this review. The competition name, official organizer rubric, submission fields, and deadline still need verification. Treat this as a review of the local candidate against the brief.

| Criterion from the brief | Reviewer check | Evidence |
| --- | --- | --- |
| A clear outpatient workflow | Follow one overdue case from due detection through simulated outreach, staff reply review, booking or escalation, and evidence-backed disposition. | [Demo walkthrough](DEMO_GUIDE.md) |
| Meaningful staff control | Use a synthetic ambiguous response or opt-out. Follow the review queue and inspect the actor, decision, reason and UTC timestamp. | [Operations evidence](OPERATIONS.md) |
| Measured implementation | Reconcile the four-case analytics fixture and distinguish a delivered message, an acknowledgement, a booking, and a verified completion. | [Reporting](REPORTING.md) |
| Useful classification | Rerun the baseline fixture and inspect confusion and escalation errors. Inspect how the app treats invalid or uncertain suggestions. | [Classifier evaluation](CLASSIFIER_EVALUATION.md) |
| Reproducible local demo | Start from source or a container, sign in with synthetic staff, inspect the 100 case fixture, and reset it. | [Container setup](CONTAINER_SETUP.md) and [case fixture](DEMO_SCENARIOS.md) |
| Reliable workflow | Replay an operation, run competing work, and stop and restart the process with a pending retry. | [Reliability evidence](RESTART_AND_LATENCY.md) |
| Clear boundaries | Inspect demo-mode isolation, scoped local adapters, and the staff permissions. | [Defensive review](SECURITY_REVIEW.md) and [requirement audit](RELEASE_AUDIT.md) |

## Five improvements to prioritize

1. Confirm the organizer’s criteria, eligibility, and submission format. Replace the brief-based review with a criterion-by-criterion evidence map once the rules arrive.
2. Validate the workflow assumptions with a clinic coordinator and reviewer. Use synthetic records to check whether the queue, consent rules, and handoffs fit their work. [Discovery checklist](01_DISCOVERY.md)
3. Compare RecallOS with representative patient worklists and reminder tools. Document where evidence-backed closure changes the workflow and where the products overlap.
4. Improve classifier evaluation on a second, independently labeled set. Track the seven false escalation suggestions from the first fixture and report the next set’s results separately. [Classifier results](CLASSIFIER_EVALUATION.md)
5. Rehearse the demo with someone who has never used the app. Start with one overdue case, end on its audit trail, and show the recovery denominator alongside the rate. [Demo walkthrough](DEMO_GUIDE.md)

For the organizer-specific review, confirm the event page and rules, category, judging criteria, submission format, and deadline against materials from the product owner or organizer. Keep real-world impact claims tied to customer evidence when such evidence becomes available.
