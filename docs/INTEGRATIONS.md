# Local integration contracts

The Integration Center shows the mode, current availability, and most recent recorded activity for each local adapter. Integration data and settings are scoped to the signed-in clinic. Use the [synthetic demo](DEMO_GUIDE.md) to exercise the adapters.

| Adapter | Operation |
| --- | --- |
| Clinic data | Validate or commit selected patient and follow-up rows through `POST /api/imports/{kind}`. Export through `GET /api/exports/{kind}`. An administrator previews rows before committing. A batch with errors has no writes. |
| SMS and email | Staff review a case's resolved draft, record a simulated attempt, and inspect its local delivery receipt. Disabling clinic outreach pauses new dispatches. |
| Scheduling and calendar | Staff book and update a local appointment or callback. The persisted clinic calendar rejects conflicting slots. |
| Inbound responses | Use `POST /api/replies` as a signed-in coordinator or reviewer with the session's antiforgery token. This is the local webhook simulation. |

## Inbound request

Send a JSON object containing `eventId`, `body`, and optional `caseId` and `patientExternalId`. The case is matched only when both identifiers agree within the session's clinic. If matching is uncertain, staff see the response in the unmatched inbox. Confirmation of a match is required before staff can approve an action.

Event IDs are unique within a clinic. Replaying the same payload returns the recorded reply with `replayed: true`. Reusing an ID with different content or source identifiers returns a conflict. The request uses the staff session cookie and `X-Recall-CSRF` antiforgery header for mutations. The versioned contract is available at `GET /openapi/v1.json` after signing in.

## Import validation

The CSV importer checks headers, row size, clinic-local patient IDs, and normalized duplicate identifiers before writing. Dates need an explicit offset or `Z` and can include fractional seconds. The server validates the batch again on import. The export quotes fields and prefixes formula-like values so spreadsheet applications treat them as text.
