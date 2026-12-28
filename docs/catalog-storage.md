# Catalog storage

The API stores templates, graphics and logos in a database that operators choose at startup. SQLite is the default, and PostgreSQL is supported through the same model and HTTP contracts.

## Configuration

The API reads [appsettings.json](../Gufel.QrRender.Api/appsettings.json) at startup. Its default configuration is

```json
{
  "Storage": { "Provider": "Sqlite" },
  "ConnectionStrings": { "QrRender": "" }
}
```

Only the selected provider is registered. Management and rendering use the same database. Restart the process or recreate the container to change providers. Switching providers does not copy data.

Docker sets `Storage__Provider=Sqlite` and `ConnectionStrings__QrRender=Data Source=/data/qrrender.db`. These environment variables take precedence over JSON. For PostgreSQL, override both when starting the same image. The PostgreSQL Compose file supplies both values using the external `POSTGRES_PASSWORD`.

| Setting | Environment form | Default | Values |
| --- | --- | --- | --- |
| `Storage:Provider` | `Storage__Provider` | `Sqlite` | `Sqlite`, `PostgreSql` (case-insensitive) |
| `ConnectionStrings:QrRender` | `ConnectionStrings__QrRender` | `Data Source=qrrender.db` for SQLite | ADO.NET connection string |

Rules:

- SQLite gets a persistent local file default only when no connection string is configured. The API enables `Foreign Keys=True` on every SQLite connection.
- PostgreSQL requires `ConnectionStrings:QrRender`; startup fails when it is missing.
- Unknown providers and startup initialization failures stop the process before the API serves traffic. Diagnostics redact passwords, user names and connection strings, and there is no fallback to the embedded catalog.
- In Docker the image's default SQLite path is `/data/qrrender.db`; override `ConnectionStrings__QrRender` to point elsewhere. PostgreSQL deployments should set both `Storage__Provider=PostgreSql` and `ConnectionStrings__QrRender`.

### Local examples

SQLite with defaults (creates `qrrender.db` in the working directory):

```sh
dotnet run --project Gufel.QrRender.Api
```

SQLite with an explicit fresh file:

```sh
Storage__Provider=Sqlite \
ConnectionStrings__QrRender="Data Source=/var/lib/qrrender/catalog.db" \
dotnet run --project Gufel.QrRender.Api
```

PowerShell equivalent:

```powershell
$env:Storage__Provider = "Sqlite"
$env:ConnectionStrings__QrRender = "Data Source=C:\data\qrrender.db"
dotnet run --project Gufel.QrRender.Api
```

PostgreSQL against a fresh database:

```powershell
$env:Storage__Provider = "PostgreSql"
$env:ConnectionStrings__QrRender = "Host=127.0.0.1;Port=5432;Database=qrrender;Username=qrrender;Password=<secret>"
dotnet run --project Gufel.QrRender.Api
```

The directory or parent folder for a SQLite file and the PostgreSQL database must exist and be writable before startup. The API applies pending migrations and runs the initial import before it begins listening.

## Migrations

Migrations live under `Gufel.QrRender.Api/Infrastructure/Storage/Migrations`. There are separate migration sets for the two concrete contexts:

- `SqliteCatalogDbContext` — `Infrastructure/Storage/Migrations/Sqlite`
- `PostgreSqlCatalogDbContext` — `Infrastructure/Storage/Migrations/PostgreSql`

Restore local tools and add a migration to both sets whenever the model changes:

```sh
dotnet tool restore

dotnet ef migrations add <MigrationName> \
  --project Gufel.QrRender.Api \
  --context SqliteCatalogDbContext \
  --output-dir Infrastructure/Storage/Migrations/Sqlite

dotnet ef migrations add <MigrationName> \
  --project Gufel.QrRender.Api \
  --context PostgreSqlCatalogDbContext \
  --output-dir Infrastructure/Storage/Migrations/PostgreSql
```

The API applies pending migrations automatically on startup. To pre-apply migrations without starting the host:

```sh
dotnet ef database update \
  --project Gufel.QrRender.Api \
  --context SqliteCatalogDbContext \
  --connection "Data Source=qrrender.db"

dotnet ef database update \
  --project Gufel.QrRender.Api \
  --context PostgreSqlCatalogDbContext \
  --connection "Host=127.0.0.1;Port=5432;Database=qrrender;Username=qrrender;Password=<secret>"
```

## Initial import

On first use, after migrations, the API imports the shipped catalog once in a single transaction:

- 29 templates (`1`–`29`)
- 389 graphics grouped into 25 frames, 28 balls and 21 complete body styles (16 variants each)
- 7 SVG logos

The completion marker (`InitialCatalogVersion = 1`) is stored in the `CatalogMetadata` table in the same transaction. A failed import rolls back every inserted row and the marker, so the next startup retries cleanly. Once the marker exists, restarts never re-import defaults: edits, deletions and an intentionally emptied catalog are preserved.

`BuiltInCatalog` in `Gufel.QrRender.Providers` exposes the same resources used by the standalone library, including numeric strings in the original JSON.

## Backup and restore

Always back up the database before upgrades and before running a rollback, while writes are stopped.

### SQLite

The file is the database. With the compose volume from `docker-compose.sqlite.yml`:

```sh
docker compose -f docker-compose.sqlite.yml stop api
docker run --rm \
  -v gufelqrrender_qrrender-sqlite-data:/data \
  -v "$PWD/backups:/backup" alpine \
  cp /data/qrrender.db /backup/qrrender-$(date +%Y%m%d%H%M%S).db
docker compose -f docker-compose.sqlite.yml start api
```

For a local file, stop the API and copy `qrrender.db` (and any `-wal`/`-shm` sidecar files if present) with the process stopped. Restore by placing a compatible backup at the configured path before starting the replacement API container.

### PostgreSQL

Back up with `pg_dump` in custom format:

```sh
docker compose -f docker-compose.postgresql.yml exec -T postgres \
  pg_dump -U qrrender -d qrrender -Fc > qrrender.dump
```

Restore into a fresh database (or after recreating the database) with `pg_restore`:

```sh
docker compose -f docker-compose.postgresql.yml exec -T postgres \
  pg_restore -U qrrender -d qrrender --clean --if-exists < qrrender.dump
```

Keep the password in the environment or an external secret store; do not bake credentials into compose files or images.

## Rollback

1. Stop writes and back up the database.
2. Stop the database-aware API container.
3. To roll back to the last release that rendered only its embedded catalog, start that image. It ignores the database and renders its fixed built-in templates.
4. Keep the database intact for redeployment of a database-aware release. Before running an older database-aware release, restore a backup compatible with that release's migrations.

Because migrations are applied before traffic is served, never run a newer image's migrations against a database you intend to roll back to an incompatible older database-aware release without a verified backup.
