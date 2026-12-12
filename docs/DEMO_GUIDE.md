# RecallOS synthetic demo

The demo creates a fictional clinic with 100 follow-up cases. Use synthetic entries for any records you add.

## Start

If you received a ZIP, extract it and run `pwsh -File Start-RecallOS.ps1 -ManualRecovery` from the new folder. The Windows x64 bundle includes the ASP.NET Core runtime. A framework-dependent build requires ASP.NET Core runtime 10.0.16 or later in the .NET 10 series. Use `-Dotnet C:\path\to\dotnet.exe` to select a runtime explicitly.

For a source checkout, restore the API and frontend packages as described in the README. Run `pwsh -File scripts/start-demo.ps1 -ManualRecovery`. Add `-Port 5082` if the default port is occupied.

Open [the local console](http://127.0.0.1:5080) and choose **Use synthetic demo**. The fixture accounts use the `@recallos.test` suffix and the synthetic password `RecallDemo2026!`. The account names are `admin`, `system`, `coordinator`, `reviewer`, `frontdesk`, `analyst`, and `juniper`. Juniper belongs to a separate test organization.

## Walkthrough

1. In **Recovery automation**, choose **Run due checks** and confirm **Run recovery**. In the **Follow-up queue**, open a case ready for contact.
2. Approve the contact. Review the simulated receipt and the case timeline.
3. Open the case's **Response inbox** link and simulate “Please call me back.” Review the suggested intent and approve the callback action.
4. From the case, schedule a callback and check the booking in **Scheduling**. On the case, choose **Verify outcome**, select the disposition, and add a synthetic evidence reference and source. Verifying the booking records an appointment disposition. Verified completion counts follow-up or callback completion.
5. Review the case timeline and analytics. To demonstrate a failure, simulate a failed contact or submit a reply with an incorrect external ID. Submit the same event ID again to demonstrate reply deduplication.
6. In **Evaluation lab**, inspect classifier metrics and the confusion matrix. **Reset synthetic demo** replaces the clinic's synthetic cases and recreates the 100-case fixture. Audit history records the reset.

The [scenario fixture](DEMO_SCENARIOS.md) records the expected results for all 100 cases and the test command that checks them.

## Build and recover

- The source demo stores its database under `.run/recallos.db`. The extracted bundle uses `data/recallos.db`. Startup applies SQLite migrations before seeding the fixture.
- On a running Docker host, `docker compose up --build --wait` starts the app on localhost port 5080. The `recallos-data` volume retains the database and signing keys.
- Stop the app before copying the database and signing-key directory. Protect the key backups. Restore to matching paths on the same build, or provide a fresh database path and reseed the demo.
- Run `pwsh -File scripts/package-demo.ps1` from the source to produce the local runnable ZIP. It includes the compiled React console, application, guide, and evidence.
- A real clinic rollout requires a separate deployment review and verified integrations. PostgreSQL migration files are provided for validation in a representative environment.
