# Operational evidence

## Audit

The case timeline links administrators to the Audit Center filtered to that follow-up. Each entry shows its actor, target, transition or reason, UTC timestamp, and correlation ID. Copy the ID from a response's `X-Request-ID` header to trace that action in the Audit Center. Recovery cycles use a generated correlation ID for related worker events.

Audit reads are clinic-scoped and administrator-only. The application exposes no update or deletion route for audit rows.

## Alerts and recovery

Alerts are retained for overdue work, replies awaiting review, and recovery failures. An alert opens the matching case or the specific reply. Coordinating staff can acknowledge it. Acknowledgement records the actor and time and removes the alert from the unread list.

`GET /health/live` indicates that the web process can respond. `GET /health/ready` verifies the database and the enabled worker. A manually operated demo reports the automatic worker as disabled. The Recovery Automation screen shows the worker state, last successful cycle, case failure count, and workflow history for the signed-in clinic.

A case with a recoverable configuration error records a failure, keeps one alert, and schedules its next check. Repeated failures route to escalation after the worker threshold. Process restart preserves the scheduled case and attempt history. [Restart and latency evidence](RESTART_AND_LATENCY.md)
