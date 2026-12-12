# Go -> ASP.NET Core (Oracle + Dapper) port

Status: foundation + vertical slice. The Go API has been removed (see git history for `apps/api`).

## Status
All 283 Go routes have an ASP.NET equivalent (`dotnet run --project src/Devlane.Api -- --routes` prints the route table). 21 Oracle migrations (000001-000098) apply cleanly on an empty schema. The code is split into `Domain`, `Application`, `Infrastructure` and `Api` projects under `src/` (`Devlane.slnx`); see the root `CLAUDE.md`. Tests: `dotnet test tests/Devlane.Api.Tests` (Go<->.NET bcrypt/AES-GCM compatibility).

## Verified with apps/web
27 main screens load against this API (headless Chromium, fresh Oracle schema, no API errors). `apps/web/.env`: VITE_API_BASE_URL=http://localhost:8080.

## Known gaps
- Redis, RabbitMQ, MinIO/S3, SMTP and GitHub/Slack calls compile and degrade gracefully but were never run against live services.
  Attachment upload (presigned PUT, supported by apps/web) is therefore untested end to end.
- Notifications are in-app only: the Go email and Slack fan-out for issue events is not ported.
- Screens were loaded, not exercised click by click; write flows were verified at API level.
- JSON emits non-ASCII as \uXXXX escapes (equivalent JSON).
- Data in an existing Postgres (Go) deployment is not migrated to Oracle.

## Library mapping
Gin->ASP.NET Core | GORM->Dapper+Oracle.ManagedDataAccess.Core | golang-migrate->Infrastructure/Persistence/Migrator.cs |
go-redis->StackExchange.Redis | amqp091->RabbitMQ.Client | minio-go->AWSSDK.S3 | godotenv->DotNetEnv |
x/crypto bcrypt->BCrypt.Net-Next | excelize->ClosedXML | SMTP->MailKit (these last four are referenced, not yet used)

## Oracle porting rules (apply to each of the 34 Postgres migrations)
- UUID -> VARCHAR2(36) (Dapper Guid handler); BOOLEAN -> NUMBER(1); TIMESTAMPTZ -> TIMESTAMP stored as UTC; TEXT -> CLOB or VARCHAR2(4000)
- JSONB -> CLOB with `IS JSON` check (query with JSON_VALUE); `now()` -> `SYS_EXTRACT_UTC(SYSTIMESTAMP)`
- `''` is NULL in Oracle: drop NOT NULL on text columns that Go defaulted to ''.
- Oracle 11g-style: no `IF NOT EXISTS`, no `RETURNING` (use `RETURNING ... INTO`), pagination via `OFFSET n ROWS FETCH NEXT m ROWS ONLY`
- Identifiers max 128 chars (23ai) / 30 (older); avoid reserved words (e.g. a column named `comment`, `level`, `number`)
- Bind params use `:name`, not `@name`/`$1`

## Remaining (per layer, ~33k Go lines, 295 routes)
store (43) -> service (32) -> handler/endpoints (43) -> queue consumers (BackgroundService) -> redis rate limit,
minio uploads, mail, github/slack integrations, oauth, realtime. Add xUnit + Testcontainers (Oracle) tests.
Not yet verified against a live Oracle instance.

## Local Oracle
`docker compose up -d oracle` (container `devlane-oracle`, host port 1523, SYSTEM password `Devlane_Dev1`), then once:
`docker exec -i devlane-oracle sqlplus -s system/Devlane_Dev1@localhost:1521/FREEPDB1 < scripts/oracle/init-devlane-user.sql`
(drop the ALTER SESSION line; connecting to FREEPDB1 already selects the PDB). Set DB_PORT=1523 in `src/Devlane.Api/.env`.
Verified end-to-end on Oracle Free: migrations 1-2, sign-in (bcrypt hash produced by Go), sessions, workspace CRUD, members.
Gotcha: ODP.NET cannot bind Guid, so pass ids as `id.ToString()`; the Guid type handlers are read-only.
