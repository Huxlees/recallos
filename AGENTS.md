# Working on RecallOS

Read [Start here](docs/00_START_HERE.md) and the current [roadmap](docs/IMPLEMENTATION_ROADMAP.md). Preserve the complete product scope and use the requirement IDs from the [traceability matrix](docs/PRODUCT_REQUIREMENTS.md) in implementation and evidence.

- Continue autonomously across the local implementation phases. Use the phase exit criteria to verify progress. Follow and maintain the [execution prompt](docs/EXECUTION_PROMPT.md).
- Use synthetic data for development, tests, demonstrations, and evidence. Keep outbound communication in the local simulator and keep sensitive decisions under staff control. See the [security design](docs/SECURITY.md).
- Verify case outcomes with an authorized staff action, a reason or evidence reference, and an auditable timestamp. Delivery, acknowledgement, and scheduling each have their own records and metrics.
- Use persisted data for displayed metrics. Connect each user action to validation, permissions, business logic, and persistence as applicable. Include loading, error, and empty states in operational screens.
- For each implementation phase, identify relevant requirements, implement the approved work, run the corresponding checks, review the diff, and update documentation and evidence. Report actual results and outstanding work.
- Commit and push each roadmap prompt checkpoint separately to the authorized Git destination. Include the stage remark and verify the remote revision as described in the [execution prompt](docs/EXECUTION_PROMPT.md).
- Keep the public repository focused on the application, reproducible setup, synthetic fixtures, tests, and evidence judges need to assess the challenge. Keep local tooling, generated output, and private working notes in ignored paths.
- Coordinate changes to migrations, shared contracts, and workflow transitions. Keep tenant isolation, consent, restart recovery, and idempotency covered as these paths evolve.
- Obtain explicit authorization before external deployment, publication, external messaging, or submission.
