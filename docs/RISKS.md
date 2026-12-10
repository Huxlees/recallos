# Risk register

Initial ratings are planning judgments. Review them at every major phase boundary and update the owner, mitigation, and evidence when work starts.

| ID | Risk and signal | Initial impact | Mitigation and verification | Owning phase |
| --- | --- | --- | --- | --- |
| K01 | Breadth crowds out a working recovery lifecycle. Screens appear before data and acceptance tests. | High | Finish one complete cross-module journey early, integrate every new screen with real commands and data, and audit against the matrix before release. | Business workflows |
| K02 | Duplicate attempts or lost actions after concurrent execution or restart. | High | Persist action keys and leases, test multiple workers and interruption points, and record reconciliation behavior. | Business workflows |
| K03 | Outreach, scheduling, or a reply incorrectly counts as verified completion. | High | Guard closure with staff evidence and reconcile report counts against known fixture outcomes. | Business workflows |
| K04 | Staff can read across tenants, approve actions without permission, or export unauthorized records. | High | Enforce scoping and authorization at the API and query layers, with two-tenant regression checks from the platform phase. | Platform |
| K05 | Simulated messages are taken for live delivery or synthetic data is replaced by real records. | High | Keep local adapters as the demo defaults, label simulated results, keep demo fixtures synthetic, and verify those constraints in release checks. | Business workflows, delivery |
| K06 | Classifier chooses the wrong route because of ambiguity, missing context, or untrusted text. | High | Validate structured output, retain staff review and opt-out controls, and measure escalation errors on a labeled corpus. | Business workflows, reliability |
| K07 | SQLite and PostgreSQL differ in transaction, indexing, or migration behavior. | High | Verify migrations and critical concurrency paths on each advertised provider. | Platform, reliability |
| K08 | Required SDK, container runtime, or competition hosting is unavailable. | High | Verify .NET 10 tooling once available, use fresh local and container installs, and keep a self-contained judging workflow. | Platform, delivery |
| K09 | Deadline or rubric assumptions drive the wrong release priorities. | High | Verify organizer materials and replan time around actual submission requirements. | Discovery, delivery |
| K10 | Scheduling creates conflicts or inaccurate due times. | High | Exercise concurrent bookings and timezone boundaries with controlled clocks and database-backed tests. | Business workflows |
| K11 | Untrusted imports, webhook payloads, or analytics exports compromise data integrity. | High | Bound inputs, enforce authorization and event uniqueness, preview imported changes, and test CSV output against formula interpretation. | Complete UI and integrations |
| K12 | Demo and benchmark evidence cannot be reproduced. | High | Version fixtures and code, reset from seed, and record commands, configuration, outputs, and failures. | Reliability, delivery |
