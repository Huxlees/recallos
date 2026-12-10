# Security and demonstration boundaries

RecallOS is a synthetic healthcare operations demonstration. Its local transport adapters simulate delivery and can record manual contacts. A real clinic deployment requires a separate review of vendor security, clinical oversight, operational recovery, and applicable legal requirements.

## Planned safeguards

| Area | Design and planned verification |
| --- | --- |
| Staff identity | Use ASP.NET Core Identity and server-side policies. Enforce role and organization scope on reads, mutations, reports, and exports. Verify login, disabled users, session revocation, unauthorized actions, and cross-tenant access. |
| Consent and approval | Recheck consent, contact preferences, case status, and required approval at dispatch. Record denial, opt-out, and approval decisions so operators can explain why action did or did not proceed. |
| Credentials and configuration | Load secrets through the environment or development secret storage, exclude local configuration from source control, and seed synthetic credentials only in explicit demo or development mode. |
| Patient and integration data | Default to synthetic fixtures. Limit what logs, errors, evidence captures, and exports record. Verify adapter capabilities and credential scope when applicable. |
| Browser and API | Plan defenses for request forgery, unauthorized origins, unsafe rendering, input and file validation, request limits, and inappropriate outbound access. Return scoped errors and use secure session settings for the intended environment. |
| Classification | Treat incoming text as untrusted data. Give model adapters no operational tools or secret access. Validate provider output and route ambiguous or low-confidence cases to staff review. |
| Audit and recovery | Keep an attributable, write-once audit history through app permissions. Correlate dispatch, response, and staff actions. Test restart recovery and document backup and restore for the selected delivery setup. |

Prompt 18 calls for an independent defensive review of implementation and configuration, remediation with regression tests, and a record of limitations. Security and operational claims in release materials require recorded verification.
