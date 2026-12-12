# Recovery metrics

Analytics filters select cases in the signed-in clinic. The date fields select case creation dates in the browser timezone. Category and owner filter the same case cohort. The chart shows activity for those cases during the last seven UTC calendar days.

| Metric | Source and definition |
| --- | --- |
| Active and overdue follow-ups | Active cases are those outside the closed and cancelled states. An active case is overdue when its current deadline is earlier than the reporting time. |
| Overdue recovery cohort | Every selected case whose deadline has passed, including closed and cancelled cases. Keeping terminal cases in the cohort preserves their disposition in the historical report. |
| Recovered overdue cases | Cohort cases with a staff-verified follow-up or callback completion at or after the deadline. The rate is this count divided by the cohort size. An empty cohort returns a numerical rate of zero and displays an empty-cohort message. |
| Contact attempts and simulated deliveries | The attempt total counts persisted attempt records. The delivery total uses the simulator's successful delivery records. |
| Replies and unacknowledged contact | The reply total counts linked reply records. Contact without a reply counts distinct cases with at least one successful simulated delivery or documented manual contact and no linked reply. |
| Callbacks and active bookings | Booked callbacks exclude cancelled bookings. Active bookings count appointments and callbacks in the scheduled state. |
| Escalations | Recorded escalations count the persisted escalation tasks. The active escalation queue counts unresolved escalation tasks. |
| Verified outcomes | A persisted disposition records its own type. Only verified follow-up or callback completion contributes to the completion metric. |

Administrators can export the same filtered report. CSV sections cover the summary, funnel, verified outcomes, workload, and the seven daily values used in the chart. [Acceptance fixture](02_ACCEPTANCE.md#recovery-metric-fixture)
