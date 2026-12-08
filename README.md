# Campus Events Management System (CEMS)

CEMS is a server-rendered ASP.NET Core MVC/Razor application (Course Project #1). It uses ASP.NET Core Identity, EF Core with SQL Server, project-owned CSS, and an xUnit test project.

## Live deployment

| Item | Value |
| --- | --- |
| **Deployment URL** | **<https://nicos-cems-eag7a2b2e0h9guht.westus-01.azurewebsites.net>**. Azure App Service F1 (West US) with Azure SQL free offer (France Central). Deployed by [CEMS Azure Deploy run 48041966826](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/48041966826) from commit `d28a47e`. |
| Note | The free database auto-pauses when idle. The first request after a pause can take about 30 s, or show the error page once, while it resumes. Open `/Events` once before a demo. |
| Latest CI run | [GitHub Actions: CEMS Azure Deploy](https://github.com/br0skiiiii1130/CampusEvents/actions/workflows/cems-deploy-azure.yml) |
| Requirements traceability | [`RTM.MD`](RTM.MD) |

## Clone, restore, build and test

Prerequisites: .NET 10 SDK, and SQL Server LocalDB (installed with Visual Studio's "ASP.NET and web development" workload, or as SQL Server Express LocalDB).

```cmd
git clone https://github.com/br0skiiiii1130/CampusEvents.git
cd CampusEvents
dotnet restore
dotnet build --no-restore
dotnet test --no-build
```

The tests need no configuration. Each test creates and drops its own disposable `(localdb)\MSSQLLocalDB` database from the real EF Core migrations. On a machine without LocalDB, set `CEMS_TEST_SQLSERVER` to a **master** connection string on another SQL Server instance (see Automated tests below). Without LocalDB and without this variable, `dotnet test` does not fail quickly: each test waits for its connection timeout, so the run appears to hang. For example, for a local default SQL Server instance in PowerShell, run this in the same window before `dotnet test`:

```powershell
$env:CEMS_TEST_SQLSERVER = "Server=.;Database=master;Integrated Security=True;TrustServerCertificate=True"
```

## Deploy (summary)

1. **Provision (once).** Do this by hand, following [`docs/Human-Deployment-Checklist.md`](docs/Human-Deployment-Checklist.md) §1–6:
   - an Azure resource group;
   - a free-offer Azure SQL `cemsdb`;
   - the reviewed migration, applied by the SQL admin;
   - the `cems_runtime` user;
   - a Windows F1 Web App with its `Production` settings;
   - Deployment Center OIDC and the `AZURE_WEBAPP_NAME` variable.
2. **Release.** Push or merge to `main`. **CEMS Azure Deploy** runs CI first (build plus SQL tests), then deploys exactly that ZIP after checking its SHA-256, and smoke-tests `/Events`. You can also start it with **Actions → CEMS Azure Deploy → Run workflow**.
3. **First Administrator (once).** Run `scripts/Bootstrap-Administrator.ps1` (checklist §7).
4. **Verify** on the deployed URL with checklist §8, then record the evidence in `RTM.MD`.

## Repository layout

- `CampusEvents.slnx`: solution file
- `src/CampusEvents/`: MVC application
- `tests/CampusEvents.Tests/`: relational (SQL Server) and authenticated HTTP tests
- `RTM.MD`: completed SRS requirements traceability matrix (one row per SRS ID)
- `docs/Project1-Traceability.md`: dated lesson-by-lesson evidence history
- `docs/Production-Readiness.md`: operational controls, configuration inventory, privileges, data inventory
- `docs/Operations-SOP.md`: deployment SOP and Release record
- `docs/Recovery-and-Incident-Response.md`: outage/restore runbook and security incident playbook
- `.github/workflows/cems-ci.yml`: CI quality gate and Release package
- `docs/Video-Walkthrough-Outline.md`: demo and code-walkthrough outline with code locations
- `docs/lessons/`: course lessons and the SRS

## Prerequisites (versions observed 2026-12-08)

- .NET SDK 10.0.404 (`dotnet --info`); `TargetFramework` **net10.0**
- EF Core and Identity packages **10.0.15**; `dotnet-ef` 10.0.15, pinned in `dotnet-tools.json` (restore it with `dotnet tool restore`)
- SQL Server LocalDB (the default) or any SQL Server instance; the author used the SQL Server 2025 default instance
- A current desktop browser. Edge and Chrome are the two browsers to record under NFR-COM-001.

## Development configuration

The connection string is **not** committed. Set it with User Secrets from the solution root:

```cmd
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True" --project src\CampusEvents
```

(A full SQL Server instance works too, e.g. `Server=.;Database=CampusEventsDb;Trusted_Connection=True;TrustServerCertificate=True`.)

Development seeding needs two classroom accounts in User Secrets. Never commit them:

```cmd
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<strong password>" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<different strong password>" --project src\CampusEvents
```

Passwords need 8+ characters with a digit, a lowercase and an uppercase letter. Seeding runs **only** in the Development environment.

## Database and application

From the solution root:

```cmd
dotnet ef migrations list --project src\CampusEvents
dotnet ef database update --project src\CampusEvents --startup-project src\CampusEvents -- --environment Development
dotnet run --project src\CampusEvents --launch-profile https
```

Run `dotnet dev-certs https --trust` once if the HTTPS certificate is not trusted. Open the printed URL and select **Events**.

Safe migration prerequisites:

- Apply migrations only to a database you own.
- Never point a migration at a shared or production database from a developer machine.
- Never use `EnsureCreated`, and never drop and recreate a database as a shortcut.
- Production migrations follow `docs/Operations-SOP.md` and are run by a human operator, never by the web app at startup.

## Automated tests

From the solution root:

```cmd
dotnet test .\tests\CampusEvents.Tests\CampusEvents.Tests.csproj
```

Each test creates and drops its own GUID-named database from the real migrations. Tests default to `(localdb)\MSSQLLocalDB`. To use another server, set `CEMS_TEST_SQLSERVER` to a **master** connection string. Never point it at an application database.

```cmd
set "CEMS_TEST_SQLSERVER=Server=.;Database=master;Integrated Security=True;TrustServerCertificate=True"
```

There are two final-seat verification procedures:

- **Automated.** `CompetingRequests_ForLastSeat_OnlyOnePersists` and `LockedWriters_WaitForEventRowLock_AndDecideFromCommittedState`. The second test holds the Event row lock, observes the blocked request in `sys.dm_exec_requests`, then releases it.
- **Manual (Lesson 7).** A controlled SQL Server lock-gate exercise in an isolated database only.

## Roles, error handling, and quality checks

- **Roles.**
  - Anyone who registers an account is a Participant.
  - The Administrator grants Organizer access on `/AdminUsers`.
  - Classroom Organizer and Administrator accounts are seeded in Development.
- **Server-side protection.** Every protected action enforces server authorization and anti-forgery validation. Nothing destructive happens on a GET.
- **Account-form limits.** Login and Register POSTs share a fixed-window budget: 5 per minute per path and address, returning HTTP 429 when exceeded. Five failed passwords lock an account for 5 minutes.
- **Errors.** Unexpected non-Development failures render the generic shared Error page (HTTP 500) with a reference ID only.
- **Time zone.** Optional setting `Application:TimeZoneId`. It is validated at startup, and an unknown zone stops the app. It sets the zone used for all start-time decisions. No zone has been approved yet (BLOCKED—POLICY UNDECIDED), so by default the host zone is used.
- **Further checks.** Browser, accessibility, security, concurrency and performance checks are tracked in `docs/Project1-Traceability.md` and `docs/Production-Readiness.md`.

If a dependency audit reports a vulnerability, inspect the advisory. Update the affected direct dependency to a compatible patched version, then rebuild and retest:

```cmd
dotnet list src\CampusEvents\CampusEvents.csproj package --vulnerable --include-transitive
```

## Release and deployment (Lesson 10: Azure App Service + Azure SQL)

| Artifact | Purpose |
| --- | --- |
| `.github/workflows/cems-ci.yml` | Reusable quality gate. Runs on PRs to `main`, on manual dispatch, or when called. Builds, runs the LocalDB tests, uploads the TRX, then produces `cems-release.zip` and `cems-release.sha256`. |
| `.github/workflows/cems-deploy-azure.yml` | Runs on push to `main`. Calls `ci` first (`needs: ci`), verifies the ZIP SHA-256, signs in with OIDC (no client secret or publish profile), deploys to the Windows Web App, and smoke-tests `/Events`. |
| `.github/workflows/cems-provision-azure.yml` | Manual dispatch only, in the protected `infrastructure` environment. Runs Bicep validate and what-if, and applies only when `apply` is true. |
| `infrastructure/main.bicep` | Windows **F1 Free** plan; HTTPS-only Web App (TLS 1.2, FTPS off); SQL logical server; **free-offer** serverless DB (`useFreeLimit`, AutoPause). It contains no firewall rules and has no secret outputs. |
| `infrastructure/sql/create-runtime-user.sql` | Template for the contained `cems_runtime` user: `db_datareader` and `db_datawriter` only |
| `scripts/New-MigrationArtifacts.ps1` | Writes the idempotent EF script, the migration bundle and their SHA-256 values to `artifacts/`. It never connects to a database. |
| `scripts/Invoke-MigrationBundle.ps1` | Operator-run. Checks the bundle digest, then reads the migration connection from a hidden prompt. |
| `scripts/Bootstrap-Administrator.ps1` | Operator-run. Creates the **first** Administrator through the app's console-only `--bootstrap-administrator` mode. It refuses if an Administrator already exists. |

Migrations are **never** run by the web app at startup or by the deploy job. A human operator applies the reviewed script as the SQL administrator.

Further reading:

- `docs/Human-Deployment-Checklist.md`: the ordered Azure steps you perform yourself.
- `docs/Deployment-Paths.md`: the manual, hybrid, automated and AI-assisted paths.
- `docs/Lesson10-Exercises.md`: answers to the Lesson 10 exercises.
- `docs/Operations-SOP.md`: the release record.

To package a release locally:

```cmd
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
```
<!-- demo video CI trigger -->
