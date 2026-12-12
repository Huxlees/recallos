# Evidence guide

Publish evidence that helps judges run the demo, reproduce a result, or verify a requirement. Use synthetic fixtures and review staged files for secrets and unnecessary patient-like information. Store private notes and raw local captures in the ignored `evidence/local/` directory.

| Record | Contents |
| --- | --- |
| [Codex usage log](CODEX_USAGE_LOG.md) | Prompt, Codex contribution, human decisions, approvals, and artifacts |
| [Implementation log](IMPLEMENTATION_LOG.md) | Stage remarks, checkpoint tags, verification results, and remote push records |
| [Test evidence](TEST_EVIDENCE.md) | Check command, environment and fixture, result, artifact, and linked requirements |
| [Final evidence index](FINAL_EVIDENCE_INDEX.md) | Discovery, requirements, architecture, Git history, tests, evaluation, security review, deployment, screenshots, demo walkthrough, and limitations |

For each implementation result, record the commit or revision when available, requirement ID, reproducible command or walkthrough, exact outcome, and the artifact location. Mark requirements as complete and verified only when evidence demonstrates their acceptance criteria. Keep unmet and deferred requirements visible.
