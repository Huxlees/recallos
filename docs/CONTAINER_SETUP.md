# Local container setup and recovery

Run the synthetic application with a Docker engine that supports Linux containers and Docker Compose. The Compose file binds the application to `127.0.0.1:5080`. Use the synthetic demo account documented in the [walkthrough](DEMO_GUIDE.md).

```powershell
docker compose -p recallos config --quiet
docker compose -p recallos up --build --wait
Invoke-RestMethod -NoProxy http://127.0.0.1:5080/health/live
Invoke-RestMethod -NoProxy http://127.0.0.1:5080/health/ready
```

The image runs the application as a non-root user. Startup applies migrations, then seeds the synthetic clinic when demo mode is enabled. The readiness response reports database connectivity and worker health. The app configuration reads `RecallOS__DemoMode`, `RecallOS__EnableWorker`, `RecallOS__KeyDirectory`, `RecallOS__DatabaseProvider`, and `ConnectionStrings__RecallOS` from the environment. The default Compose setup stores both SQLite data and signing keys in its named volume.

## Back up and restore the SQLite demo

Stop the source app before archiving the volume so the database and its journal are consistent. Store the archive in a protected local folder. It includes signing keys. The example restores into a new volume and starts a separate local instance on port 5128, preserving the source instance and backup.

```powershell
$app = docker compose -p recallos ps -aq recallos
$image = docker inspect --format '{{.Config.Image}}' $app
$volume = docker inspect --format '{{range .Mounts}}{{if eq .Destination "/data"}}{{.Name}}{{end}}{{end}}' $app
$backup = (New-Item -ItemType Directory -Path (Join-Path $PWD ('.run/backup-' + [Guid]::NewGuid().ToString('N'))) -Force).FullName

docker compose -p recallos stop recallos
docker run --rm --user 0 --entrypoint tar --mount "type=volume,source=$volume,target=/data,readonly" --mount "type=bind,source=$backup,target=/backup" $image -C /data -cf /backup/recallos-data.tar .
Get-FileHash (Join-Path $backup 'recallos-data.tar')
docker compose -p recallos start recallos

$restore = 'recallos-restore-' + [Guid]::NewGuid().ToString('N')
docker volume create $restore
docker run --rm --user 0 --entrypoint tar --mount "type=volume,source=$restore,target=/data" --mount "type=bind,source=$backup,target=/backup,readonly" $image -C /data -xf /backup/recallos-data.tar
docker run -d --name $restore -p 127.0.0.1:5128:8080 -e RecallOS__DemoMode=true -e RecallOS__KeyDirectory=/data/keys -e 'ConnectionStrings__RecallOS=Data Source=/data/recallos.db;Default Timeout=10' --mount "type=volume,source=$restore,target=/data" $image
```

Check readiness at `http://127.0.0.1:5128/health/ready`. Sign in and look up a synthetic case or patient saved before the backup. Stop the restored copy with `docker stop $restore` when verification is finished. Retain the original archive if you need the backup again.

The December 12, 2026 rehearsal used Docker Engine 29.4.3. The image built for Linux x64 and ran as user 1654. The original and restored instances reported a connected database and healthy worker. The restored instance served the React console and returned the previously inserted synthetic patient under the original session cookie.

## Validate PostgreSQL locally

Use a disposable PostgreSQL 17 database. Supply its connection string through `RECALLOS_TEST_POSTGRES` and run `pwsh -File scripts/test-browser.ps1 -UsePostgres`. The browser harness applies the PostgreSQL migration set, seeds the synthetic data, and runs the same workflow and isolation tests used for SQLite. The test suite changes its fixture database. Use PostgreSQL-native backup and restore for a PostgreSQL database.
