# Project charter

## Objective

Build a complete competition-ready healthcare operations application that helps outpatient clinic teams find overdue follow-ups, recover contact, route exceptions, and document verified outcomes. The demonstration starts with a synthetic clinic and runs the same workflow that staff would use to review cases.

## Users and scope

- Clinic administrators configure the clinic, policies, staff, and operational reporting.
- Coordinators own follow-ups, manage communications and incoming responses, and work exception queues.
- Doctors and reviewers approve designated actions and verify outcomes within policy.
- Front desk staff schedule appointments and callbacks within their permissions.
- Read-only analysts review authorized operational metrics. System administrators manage platform-level access.

The complete product includes the Command Center, patient and follow-up management, the recovery engine, workflow automation and policy design, communications, response intelligence and review, cases and staff tasks, escalation, scheduling, analytics, audit, users and permissions, integrations, settings, and the Evaluation Lab. The [requirements matrix](PRODUCT_REQUIREMENTS.md) describes the underlying capabilities, including system health and notifications.

## Delivery constraints

- Use local synthetic patient and staff data and provide resettable judge scenarios. Aim for a zero external API and required infrastructure budget.
- Run the complete workflow without an external AI key. Provide deterministic response classification and evaluate an optional local model if it can run reliably.
- Keep clinical judgment, sensitive actions, and verification with authorized staff. The classifier handles administrative intent and routes uncertain responses to review.
- Provide working local substitutes for external messaging, EHR/HMIS, and scheduling boundaries. Live connections, regulated use, and public release require separate validation and authorization.
- Use the [weighted judging criteria](RUBRIC_REVIEW.md) supplied by the product owner to evaluate the local package. Confirm the event rules and instructions before external submission.

## Definition of done

- Each approved requirement has working UI and API where applicable, business logic, durable data, validation, role enforcement, failure handling, documentation, and a reproducible check.
- A fresh setup runs locally through the documented Docker and development paths. Seed/reset supports at least 100 varied synthetic follow-up scenarios and a judge walkthrough with 100 synthetic patients with outstanding follow-ups.
- Browser evidence follows an overdue case through policy selection, simulated communication, reply review or escalation, scheduling if applicable, and staff-verified resolution.
- The workflow recovers safely from duplicate events, failed delivery, wrong patient matches, and interrupted processing. Audit records explain the events and staff decisions.
- Dashboards and reports derive values from persisted records. Every advertised action works and every simulation is labeled.
- The final review includes a requirement-by-requirement audit, actual test and evaluation results, documented limitations, and a reproducible competition package.
