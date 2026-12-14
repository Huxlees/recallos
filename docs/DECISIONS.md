# Decisions and open questions

## Baseline for product-owner review

| ID | Decision | Reason |
| --- | --- | --- |
| D01 | Use a .NET 10 modular monolith with API and BackgroundService, backed by EF Core. | Keep deployment and local debugging simple while preserving module boundaries. |
| D02 | Use SQLite for the local demo. Design for PostgreSQL and prove migration and concurrency behavior on that provider before declaring support. | Keep local startup self-contained and surface portability issues early. |
| D03 | Use React, TypeScript, Tailwind CSS, and accessible custom UI primitives. | Support an accessible, responsive staff console with typed API contracts. |
| D04 | Keep workflow policies deterministic and versioned. Separate an action suggestion, approval, execution, and outcome verification into observable records. | Make staff decisions traceable and preserve the meaning of existing cases when policies change. |
| D05 | Run a deterministic administrative response classifier by default. Use a schema-validated optional local provider subject to evaluation. | Keep recovery usable without credentials, network access, or local model hardware. |
| D06 | Ship a local-only synthetic demo with simulated integration adapters. | Make the full journey resettable, repeatable, and independent of paid services. |
| D07 | Plan verification with xUnit, Vitest, Playwright, Docker, and GitHub Actions. | Connect each requirement to a reproducible result suitable for engineering and competition review. |
| D08 | Sequence the build around a single verified recovery journey, then expand policy variants, operations pages, integrations, and release evidence. | Expose the highest-risk workflow dependencies early while keeping every module in the roadmap. |

## Decisions to resolve

| Question | When to settle it |
| --- | --- |
| What is the competition name, submission deadline, and required artifact set? | Confirm against organizer materials before submission. The [judging review](RUBRIC_REVIEW.md) uses the criteria supplied by the product owner. |
| Which clinic type and staff personas should anchor the demo, and which claims can be validated with customer evidence? | Prompt 01 discovery. Keep unvalidated operational assumptions labeled. |
| Which outcomes should count as recovered, which staff roles can verify them, and what qualifies as evidence? | Prompt 02 product requirements. Include the rules and reporting denominators in test fixtures. |
| Which permissions belong to the six roles and which are clinic configurable? | Prompts 02–03. Confirm cross-organization and cross-clinic access constraints. |
| What case states, retry patterns, timezone policy, and scheduling conflict rules are required? | Prompt 03, with thresholds grounded in the selected demo clinic assumptions. |
| Where will the Git checkout and CI live, and how will the .NET 10 SDK and Docker runtime be made available? | Resolve before the platform implementation in Prompt 04. |
| Which response languages and ambiguity threshold should the Evaluation Lab cover, and can an optional local model run on demo hardware? | Set an initial corpus scope in Prompt 02 and verify provider feasibility in Prompt 09. |
| What is the release venue and who authorizes publishing or external deployment? | Confirm before Prompt 22 and the final submission phase. |
