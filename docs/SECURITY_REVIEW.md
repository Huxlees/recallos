# Security review and remediation

The source review covered session authority and antiforgery, clinic scoping, staff permissions, input parsing and rendering, CSV output, synthetic seed data, and local deployment configuration. Codex Security recorded three findings for the pre-fix working-tree snapshot. The same Codex chat performed the source review.

| Finding | Fix | Verification |
| --- | --- | --- |
| Front-desk users could request case and patient details beyond their scheduling duties. | Restrict detailed records to coordinating roles. Front-desk case reads return a scheduling projection without contact information or review content. | The browser suite checks front-desk scope, permitted scheduling context, restricted roles, and separation between clinics. |
| Clearing a browser cookie at sign-out left other existing staff tickets valid. | Sign-out rotates the staff user's Identity security stamp and records the event. | The browser suite signs a synthetic account in twice and checks that sign-out invalidates both sessions. |
| A seeded database carried demonstration accounts across a configuration change. | Reject databases containing seeded clinic IDs outside demo mode. Reserve the fixture addresses and published password outside demo mode at sign-in and in Identity account validation. | The browser harness checks the seeded database startup refusal, then verifies that a clean non-demo HTTPS host denies the published login and leaves the caller unauthenticated. |

On December 12, 2026, npm reported zero advisories for the locked dependency graph. The locked NuGet restore completed with direct and transitive advisory checks enabled. A later online advisory rerun was blocked by unavailable package-service DNS; an offline restore using the local cache succeeded but did not provide fresh advisory data. The audited dependency updates cover Identity, the OpenAPI transitive dependency, the SQLite bundle, and the frontend build and test tooling.

The evidence covers the synthetic deployment, local adapters, and administrator-managed staff sessions. Real clinic deployments still need a separate assessment of data retention, key protection, vendor credential management, and hosting controls. [Demonstration boundaries](SECURITY.md)
