# IISHF Website — Copilot Instructions

An Umbraco 12 (.NET 7) CMS website for the International Ice Sledge Hockey Federation, with
custom controllers/services for tournament & event management layered on top of Umbraco content.

## Solution layout

- `IISHF/` — the Umbraco web app (Startup/Program, Views, wwwroot, uSync config). This is the
  `WORKING_DIRECTORY` for build/publish.
- `IISHF.Core/IISHF.Core/` — almost all application logic: interfaces, services, controllers,
  Dapper/SQL infrastructure, Umbraco composers, SignalR hubs. `IISHF` references this project.
- `IISHF.ExcelToPdf/` — small isolated project wrapping LibreOffice-based Excel→PDF conversion
  (`IExcelToPdf`, registered as `ExcelToPdfLibreOffice`).
- There is no test project in the solution — the CI `dotnet test` step is a no-op today.

## Build

```powershell
dotnet restore "IISHF Website - Umbraco.sln"
dotnet build "IISHF Website - Umbraco.sln" --configuration Release
```
CI (`.github/workflows/IISHF20240628191616.yml`) builds/publishes only the `IISHF` project
(`dotnet build IISHF`, `dotnet publish IISHF`) and deploys to Azure Web App on push to `master`.
Razor views are **not** precompiled (`RazorCompileOnBuild`/`RazorCompileOnPublish` = false), so
Umbraco backoffice edits to views take effect without a rebuild.

## Architecture: dual data pipelines (Umbraco content vs. custom SQL)

The most important thing to understand before touching event/tournament code is that this app is
mid-migration from storing operational data as Umbraco content nodes to storing it in dedicated
SQL tables accessed via Dapper stored procedures:

- `IEventDataService` has two implementations — `UmbracoEventDataService` (legacy, writes through
  the Umbraco content pipeline) and `SqlEventDataService` (writes directly to SQL via Dapper +
  stored procs, defined in `IISHF.Core/Infrastructure/Database/Scripts/00{1,2}_*.sql`). Which one
  is injected is controlled by the `EventDataStore:UseCustomTables` flag in `appsettings.json`.
  `EventDataMigrationService` (exposed via `MigrationController`, `POST /api/migration/all`)
  copies existing Umbraco data into the SQL tables — run this before flipping the flag to `true`.
- `SqlTournamentDataService` is **always** registered (not feature-flagged) and dual-writes
  tournament data to both Umbraco and SQL. Media, documents, and member accounts remain in
  Umbraco only regardless of the flag.
- `tournamentKey` (the Umbraco content node GUID) is the partition key across all four custom SQL
  tables, enforced by composite UNIQUE constraints — every read/write for event data is scoped to
  exactly one event via this key.
- When adding a new event/tournament data operation, add it to `IEventDataService` (or the
  tournament equivalent) and implement it in **both** the Umbraco and SQL service classes so
  behaviour stays consistent regardless of the flag's state.

## Other architectural notes

- **Background task queue**: high-frequency writes during live events (score updates, rankings,
  placements) should go through `IBackgroundTaskQueue`/`QueuedHostedService` rather than writing
  synchronously on the request thread, to avoid DB lock contention.
- **SignalR**: `DataHub` (mapped at `/dataHub`) + `DataPushService` push live updates to clients;
  Azure SignalR is used in production (`Microsoft.Azure.SignalR` package).
- **Email**: `IEmailService` is resolved at runtime based on the `EmailProvider` config value
  (`SMTP` → `SmtpEmailService`, `SENDGRID` → `EmailService`) — don't inject a concrete email
  service directly.
- **ITC (team submission) approval workflow**: `ItcStateMachine.Evaluate` (in
  `IISHF.Core/State/`) centralizes the derivation of a team's ITC state from Umbraco content
  properties — prefer extending this rather than re-deriving state inline in controllers/views.
- **Data protection keys** are persisted to `C:\Sites\iishf.com\DataProtection-Keys` on disk
  (see `Startup.cs`) so antiforgery tokens/sessions survive app restarts — this is host-specific
  and only relevant on the deployed IIS/NSSM box, not local dev.
- Controllers are split into `Controllers/ApiControllers` (JSON APIs, e.g. `EventsController`,
  `TournamentManagementController`, `MigrationController`) and `Controllers/SurfaceControllers`
  (Umbraco surface controllers backing Razor forms/views, e.g. `RegisterController`,
  `ContactController`).
- `uSync` config lives in `IISHF/uSync/` and is used to sync Umbraco doctypes/settings as files;
  `uSync\v9\**` is explicitly excluded from compilation/content (legacy, do not resurrect).

## Conventions

- Nullable reference types and implicit usings are enabled in `IISHF` (not necessarily in
  `IISHF.Core`/`IISHF.ExcelToPdf` — check each `.csproj`).
- Interfaces live in `Interfaces/`, implementations in `Services/` (or `Services/Data/` for the
  SQL/Umbraco data-layer pair), following an `IXxxService`/`XxxService` naming pattern registered
  as scoped services in `Startup.ConfigureServices`.
- `appsettings.json` contains live production secrets (SMTP password, SendGrid key, Service Bus
  key, SQL connection string) checked into the repo — treat this file as sensitive; do not print,
  log, or copy its contents elsewhere, and avoid introducing new secrets the same way if avoidable.
