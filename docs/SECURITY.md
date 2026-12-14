# Security and demonstration boundaries

RecallOS uses synthetic data and local integration simulators. The controls below apply to this build and its documented local deployment. See the [defensive review](SECURITY_REVIEW.md) and [test evidence](../evidence/TEST_EVIDENCE.md) for findings, fixes, and results.

## Implemented and tested

| Area | Enforcement and verification |
| --- | --- |
| Staff identity, permissions, and isolation (R01–R03) | ASP.NET Core Identity checks staff credentials. The server scopes data to the authenticated clinic and gates actions by role. Browser tests cover all six roles, separate clinics, front-desk scheduling projections, disabled accounts, and revocation after sign-out or an account change. [Identity tests](../web/e2e/identity.spec.ts) · [Clinic isolation](../web/e2e/recovery.spec.ts) |
| Demo credential isolation (R01, R30) | Demo mode defaults to off. Seeding runs only in explicit demo mode. Outside demo mode, startup rejects a database containing the seeded clinic IDs. Sign-in rejects the reserved fixture email domain and the published fixture password. Identity validation reserves both when creating accounts or setting passwords outside the demo. The boundary harness checks both the seeded database refusal and an HTTPS sign-in rejection on a fresh non-demo database. [QA instructions](QA.md) |
| Consent, approval, and local dispatch (R07, R09, R14) | The engine checks eligibility, consent, and approval before simulated dispatch. Tests cover consent withdrawal, approval, duplicate attempts, and retry behavior. The bundled Docker configuration and Windows demo publish on loopback. [Communication tests](../web/e2e/communications.spec.ts) · [Restart tests and evidence](RESTART_AND_LATENCY.md) · [Local startup](DEMO_GUIDE.md) |
| API request integrity (R24–R26) | The API requires antiforgery tokens for state-changing requests. The intake adapter checks authorization, clinic scope, and event identity. CSV tests cover malformed batches and formula-like inputs. [Integration tests](../web/e2e/integrations.spec.ts) |
| Classification and staff review (R11–R13, R18) | Replies are treated as untrusted input. The optional classifier adapter returns a validated suggestion and has no workflow tools. Provider tests cover invalid replies, fallback, and conflicting signals. The inbox tests show that review and staff outcome verification remain separate. [Provider tests](../tests/RecallOS.Tests/ReplyProviderTests.cs) · [Inbox tests](../web/e2e/inbox.spec.ts) |
| Audit, persistence, and recovery (R07, R18, R23, R30) | Staff and worker decisions create attributable audit records through application workflows. Audit access is role-restricted. Tests exercise stored reasons, timestamps, and correlation, while the restart and container rehearsals check durable retry and restore. [Audit tests](../web/e2e/audit.spec.ts) · [Restart evidence](RESTART_AND_LATENCY.md) · [Container recovery](CONTAINER_SETUP.md) |

## Additional safeguards in the build

- Identity uses HttpOnly, SameSite cookies, per-account lockout, and a per-IP login rate limit. The session and antiforgery cookies require HTTPS when demo mode is off.
- Responses carry a content security policy, frame and content-type restrictions, a referrer policy, and a request ID. API responses specify `Cache-Control: no-store`. The documented browser suites focus on workflow and authorization. They do not exercise every browser policy or hosting configuration.
- The default transports simulate communications locally. Request error handling returns scoped problem responses and records failure types and request IDs. Audit retention and protection against database-level modification depend on the deployment.

## Production safeguards to establish

- Configure and validate HTTPS, proxy and origin rules, network egress, monitoring, and incident response in the selected environment.
- Provision unique staff credentials and protect signing keys and integration secrets. Validate key rotation, backup access, and account recovery before live use.
- Define retention, audit export and access, recovery objectives, and restore procedures for real data. Assess clinician oversight, vendor controls, and applicable legal requirements before enabling any live integration.
