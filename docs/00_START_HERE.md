# Start here

Start with the [demo guide](DEMO_GUIDE.md) for the runnable synthetic application. The [implementation log](../evidence/IMPLEMENTATION_LOG.md) records progress and outstanding work.

1. Read the [charter](PROJECT_CHARTER.md) for the intended product and release scope.
2. Review the [requirements](PRODUCT_REQUIREMENTS.md) against the [architecture](ARCHITECTURE.md).
3. Review [proposed decisions](DECISIONS.md), [risks](RISKS.md), and [security boundaries](SECURITY.md).
4. Use the [roadmap](IMPLEMENTATION_ROADMAP.md) and the [evidence guide](../evidence/README.md) to track phase results.

## Repository layout

[View the full file structure](images/recallos-file-structure.png) to find source code, tests, scripts, and evidence by folder.

## Workspace preflight

| Item | What inspection found | Platform requirement |
| --- | --- | --- |
| Git | CLI available and local branch initialized as `main` | Record prompt checkpoints and verify them on the authorized Git remote |
| .NET | Default SDK 9.0.302. Workspace SDK 10.0.404 and ASP.NET Core runtime 10.0.16 installed | Use the workspace-local SDK and the patched runtime for builds and tests |
| Node and npm | Node 22.12.0 and npm 11.6.2 present | Select versions compatible with the locked web dependencies during platform setup |
| Docker | Engine 29.4.3 built and ran the local Linux container | Validate readiness and backup and restore with the documented commands |
| Classifier | Deterministic baseline with a reproducible 100-reply evaluation | An optional model uses the same review and validation contract |

The product owner's RecallOS execution brief informed the proposed architecture and acceptance criteria in this workspace.
