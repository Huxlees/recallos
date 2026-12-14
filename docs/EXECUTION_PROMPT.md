# RecallOS execution prompt

Continue the complete local build from the [roadmap](IMPLEMENTATION_ROADMAP.md) and [requirements matrix](PRODUCT_REQUIREMENTS.md). The product owner authorized autonomous work across the local phases. Each phase still needs its exit evidence. Use synthetic data and local simulated integrations. Obtain explicit authorization for external publishing, deployment, patient contact, and submission.

1. Read the latest workspace and evidence. Identify the next unverifiable requirement on the recovery workflow's critical path.
2. Implement a complete slice through validation, permission checks, persistence, API, and user interaction where applicable. Record a regression test for recoverable failures.
3. Run the smallest check that exercises the new behavior, then run the relevant broader suites. Inspect actual output.
4. When a check fails, capture the symptom, determine whether it comes from code, tooling, design, or fixtures, and choose the least disruptive correction that preserves scope. Update this prompt only when the correction should change future work. Update the implementation log and rerun the failed check.
5. Keep product assumptions, test evidence, the requirement matrix, and the setup guide consistent with the runnable application. Use actual measured results for claims.
6. Continue until the local application and final submission package satisfy the charter. Keep release work and external submission separate.

## Git checkpoints for the challenge

Treat each numbered roadmap prompt (00–27) as a Git checkpoint. At the last prompt in each phase, also record the phase exit criteria and their results. Continue local work when a remote is unavailable, and keep checkpoints ready to push in roadmap order.

1. Review the staged files, diff, and stage checks before committing. Include source, dependency manifests and locks, setup instructions, synthetic fixtures, tests, and judge-facing evidence as needed for the prompt. Keep machine-specific configuration, credentials, databases, caches, generated output, raw debug logs, and private notes in ignored paths. Record any failing checks or open criteria with their actual status.
2. Use a commit subject such as `Prompt 07: Persist recovery jobs and retries`. Add a remark in the commit body and [implementation log](../evidence/IMPLEMENTATION_LOG.md) with what changed, the requirement IDs where applicable, the checks and results, and remaining work. Give the checkpoint an annotated `prompt-NN` tag so it can be referenced from the evidence without embedding its own commit hash.
3. Push that checkpoint commit and tag to the authorized remote and branch as a separate update before advancing the remote to the next checkpoint. Preserve the published history. If local checkpoints accumulated, advance the remote one checkpoint at a time in order using the exact commit and tag for each push.
4. Verify that the remote branch and the commit referenced by its annotated tag match the intended commit. Record the confirmed revision, destination, and push time in the evidence at the next opportunity. If a push fails, record the blocker and retain the local checkpoint for retry. The challenge repository pushes are authorized once the destination is established. Deployment, release publication, external messaging, and submission require separate authorization.

## Current execution notes

- Start with the shared brief's outpatient clinic workflow and label discovery assumptions as unvalidated. Keep the full requirements in the plan while implementing a single complete lifecycle first.
- Use the verified workspace-local .NET 10.0.404 SDK at `.tooling/dotnet` on this host. Default PATH resolves to .NET 9. Network access in the ordinary sandbox failed. Use the local package caches after the explicitly scoped restore succeeds.
- The authorized public challenge destination is `origin/main` in [Huxlees/recallos](https://github.com/Huxlees/recallos).
- Keep package-audit failures actionable. Read the affected and patched ranges, update the direct or transitive dependency that introduces the package, regenerate locks, and verify the selected native and ASP.NET runtimes as well as NuGet references.
- Start the synthetic test server with a writable workspace database and ephemeral signing keys. Supply a persistent key directory only when the environment is set up to protect it.
- Reuse a fresh migrated SQLite fixture for browser verification. Prefer exact accessibility roles and names for browser selectors. Verify a release ZIP with its extracted application, runtime, static assets, and evidence before delivery.
- Verify concurrency on both database providers. EF can wrap PostgreSQL serialization failures, so classify the base database exception after the transaction is disposed and rerun against a fresh disposable fixture.
- Keep normal login throttling in place as the browser suite grows. The disposable synthetic test host enables a higher bounded login burst for suites that exercise several roles in one minute.
- For an inbox decision, assert the persisted follow-up work or outcome boundary as well as the reply and audit records. An unmatched reply remains visible for matching and investigation.
- Exercise restart recovery by stopping an owned process with durable work queued. Reuse the same disposable database and key directory, verify that the restarted worker consumes the work once, and report the observed environment and workload.
- Reconcile reporting and CSV exports against a fixture with known records. Match browser assertions to the case, booking, or owner created by the test so other synthetic records can coexist.
- Finish the release rehearsal from the intended source revision. Verify archive and file checksums, start the extracted launcher, and check that its runtime, console assets, fresh database, and synthetic account work.
- For reviewer-facing changes, compare benchmark claims against the committed JSON and verify screenshot targets in the rendered README or archive. Exercise fixture sign-in in demo mode and confirm its denial on both seeded and clean non-demo configurations before making credential isolation claims.
- Record Codex model and configured reasoning effort when session metadata confirms them. Use deterministic checks for mechanical verification and increase investigation depth when a failure spans persistence, permissions, or providers. Log the trigger, decision, and test result. Mark unavailable settings as unknown.
- Use the [five criteria supplied by the product owner](RUBRIC_REVIEW.md) for local judging review. Verify the event deadline and submission instructions separately before any external submission.
