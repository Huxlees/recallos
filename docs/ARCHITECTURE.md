# Architecture baseline

The [workflow, data, and API contracts](03_WORKFLOW_CONTRACTS.md) define the case transitions, persistence boundaries, and demo API behavior for implementation and verification.

Use a modular .NET 10 ASP.NET Core application with an API and BackgroundService. The React and TypeScript staff console uses Tailwind CSS, accessible custom UI primitives, and a typed API client. EF Core uses SQLite for local demonstrations. Keep the data model portable and verify critical constraints on PostgreSQL before claiming provider support. Use ASP.NET Core Identity with organization and clinic membership checks. Publish OpenAPI and use xUnit, Vitest, and Playwright for layered verification.

```mermaid
flowchart LR
    Staff["Clinic staff"] --> Console["React staff console"]
    Console --> API["ASP.NET Core API and Identity"]
    API --> Domain["Cases, policies, communication, scheduling"]
    Worker["Recovery background worker"] --> Domain
    Domain --> Store["EF Core database"]
    Domain --> Adapters["Local communication and integration simulators"]
    Domain --> Classifier["Deterministic classifier or optional local model"]
    Lab["Synthetic demo and evaluation scenarios"] --> API
```

## Boundaries and data

| Boundary | Responsibilities and records |
| --- | --- |
| Identity and clinic | Users, scoped memberships, roles, permissions, clinic settings, and session policy |
| Patient registry | Patient identifiers, contact channels, communication preferences, consent, patient history |
| Cases and scheduling | Follow-up type and priority, due time, assignee, state, tasks, escalations, appointments, callbacks, and outcome evidence |
| Recovery | Versioned policies, workflow transitions, durable jobs and attempts, retry schedule, and failed-job history |
| Communications and responses | Templates, approval records, delivery attempts, correlated inbound events, classifications, and staff overrides |
| Operations | Append-only application audit events, notifications, reports, adapter health, and reproducible evaluation runs |

Scope queries and uniqueness constraints by organization, with clinic scoping where the permission model requires it. Link records with explicit foreign keys and preserve tenant ownership across those relationships. Index eligible work by clinic, due time, and state, and job work by next-attempt time and lease. Store times as UTC instants and retain the relevant clinic timezone for calendar conversion. Prompt 03 specifies the schema, provider migrations, and overlap enforcement.

## Case workflow

Persist guarded lifecycle transitions with actor, reason, and policy version. Derive due and overdue queues from due time and actionable case status. Track delivery attempts, scheduling, and escalations in their own records. Confirm the final state vocabulary and orthogonal status fields in Prompt 03.

| Event | Planned transition or effect | Guard |
| --- | --- | --- |
| Due window reached or exceeded | Evaluate eligibility and queue a policy action. | Case active, allowed by the pinned policy version, and eligible under current preferences and consent. |
| Contact approved when required | Create a durable attempt and run the simulated adapter. | Authorized approver, valid contact, current consent, and a unique action key. |
| Simulated attempt recorded | Track delivery status and await a response or schedule the next eligible retry. | Simulation result captured independently of the case outcome. |
| Reply received | Store the event, classify administrative intent, and route for review or permitted action. | Event identity deduplicated and correlated. Uncertain matches, ambiguous results, and low confidence go to review. |
| Staff accepts or overrides | Record the decision and schedule, task, escalate, or otherwise route the case. | Authorized action and valid transition from current case state. |
| Non-response or failed attempt | Apply bounded backoff, then escalate or record a terminal job failure according to policy. | Persist attempt history and recheck pause, cancellation, and consent before action. |
| Staff verifies outcome | Record the outcome and evidence, then close according to policy. | Authorized reviewer, verification source, timestamp, and allowed outcome category. |

Use an injectable clock for deadlines and fixtures. In one transaction, persist the intended workflow action, job, and audit reference. Use unique operation and inbound event keys, conditional state changes, and job leases that recover after expiry. Keep an execution attempt record and a failed-job path for intervention. Recheck current eligibility at dispatch. Require adapter deduplication or receipt reconciliation before any future provider can be considered for use.

## API and browser design

- Use versioned REST endpoints for sessions, patients, follow-ups, work queues, policies, messages, responses, tasks, scheduling, analytics, audit, integrations, and evaluation. Expose explicit commands for approve, pause, retry, escalate, reschedule, verify, and close. Settle exact schemas, pagination, conflict responses, and error contracts in Prompt 03.
- Calculate metric definitions and cohorts centrally. Derive counts from durable attempts, deliveries, replies, appointments, and verified outcomes.
- Keep local simulations on the same API and persistence paths used for staff actions. Use an isolated seed/reset flow for synthetic fixtures and deterministic scenario advancement.
- Run local development and demo setups with documented configuration, migrations, health/readiness checks, and fresh seed procedures. Use GitHub Actions for build and test evidence after repository setup.
