# Start here

The [implementation log](../evidence/IMPLEMENTATION_LOG.md) records the current checkpoint and outstanding work. The workspace at `D:\codex\recallos` began empty and now has a local Git checkout.

1. Read the [charter](PROJECT_CHARTER.md) for the intended product and release scope.
2. Review the [requirements](PRODUCT_REQUIREMENTS.md) against the [architecture](ARCHITECTURE.md).
3. Review [proposed decisions](DECISIONS.md), [risks](RISKS.md), and [security boundaries](SECURITY.md).
4. Use the [roadmap](IMPLEMENTATION_ROADMAP.md) to approve the next phase and the [evidence guide](../evidence/README.md) to track its results.

## Workspace preflight

| Item | What inspection found | Platform requirement |
| --- | --- | --- |
| Git | CLI available and local branch initialized as `main` | Record prompt checkpoints and verify them on the authorized Git remote |
| .NET | SDK 9.0.302 present | Make a .NET 10 SDK available, then pin the chosen version and verify restore, build, and tests |
| Node and npm | Node 22.12.0 and npm 11.6.2 present | Select versions compatible with the locked web dependencies during platform setup |
| Docker | CLI found | Verify daemon, build, and Compose during platform setup |
| Ollama | Hardware capability and wrapper choice pending | Optional local comparison after validating the baseline classifier |

The product owner's RecallOS execution brief informed the proposed architecture and acceptance criteria in this workspace.
