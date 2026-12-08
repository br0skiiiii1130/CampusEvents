# CEMS — Production readiness and operational control register

Lesson 9 record. This file holds **operational controls**, kept separate from the SRS acceptance criteria (`AC-001`–`AC-013`) in [`Project1-Traceability.md`](Project1-Traceability.md). It names owners and sources. It holds **no secret values**: no connection strings, passwords, keys or participant data.

Status values: `VERIFIED`, `NOT VERIFIED`, `INCONCLUSIVE`, `NOT APPLICABLE`, `BLOCKED—HOST NOT SPECIFIED`, `BLOCKED—POLICY UNDECIDED`.

Evidence context for every "local" observation below:

- **Date:** 2026-12-08.
- **Machine:** Windows 11 with .NET SDK 10.0.404 and `TargetFramework` net10.0.
- **Packages:** EF Core and Identity 10.0.15; `dotnet-ef` 10.0.15.
- **Database:** the SQL Server 2025 default instance (`.`). Each test gets its own GUID-named database through `CEMS_TEST_SQLSERVER`, so no shared database is touched.
- **Clock:** `FakeTimeProvider` fixed at 2026-04-15 16:00Z, with a custom UTC−04 local zone.

## 1. Operational control register

| Control ID | Owner | Environment and artifact | Check / observation | Status | Decision or next action |
| --- | --- | --- | --- | --- | --- |
| OPS-ACCOUNT | Application maintainer | `Program.cs` rate limiter `account-post`; `AccountController` Login/Register POST; Identity lockout; `HardeningHttpTests` | Local test host (limit 2 per 2 s): two allowed POSTs, then 429 with `Retry-After` and the generic message. A rejected create wrote no user row. After the window, a create succeeded. Five failed passwords lock the account, and the same generic message appears for unknown, failed and locked logins. An operator unlock restores sign-in. | VERIFIED (local) / NOT VERIFIED (host) | Lab budget is 5 POSTs per minute per path and address. Lockout is 5 failures for 5 minutes. The owner must approve production values against shared-NAT campus traffic. |
| OPS-HTTP-LOG | Application/host operator | `AddHttpLogging` allowlist: RequestMethod, RequestPath, ResponseStatusCode, Duration; `CombineLogs`; `HttpLogging_RecordsMetadataFor200_429_500_WithoutSensitiveValues` | Local capture sink recorded GET 200, POST 429 and a handled 500. The fictional password, query value, cookie, antiforgery token and login email were absent. | VERIFIED (local) / BLOCKED—HOST NOT SPECIFIED | Host sink, readers and retention are pending the Lesson 10 host decision. The category is enabled only in `appsettings.Development.json`. |
| OPS-SQL / OPS-PRIV | Deployment operator / DBA | Runtime vs migration principals (section 3) | Locally, both use integrated Windows auth with full rights, because the machine is the developer's own. | NOT VERIFIED | Lesson 10 must create a least-privilege runtime principal and a separate migration identity. Never use `sa` or `db_owner` for the app. |
| OPS-SECRETS | Host operator | User secrets locally; App Service settings in Azure; cookie and Data Protection settings | Tracked files were reviewed with `git ls-files`. They contain no credentials, `.zip`/`.tar`/`.bak`/`.mdf` files or roster exports. Seed passwords exist only in user secrets. | VERIFIED (repository) / NOT VERIFIED (host) | Host key-ring persistence and TLS still need checking on the real host. |
| OPS-DATA | Data/privacy owner | Data inventory (section 5); security-event schema; `SecurityEvents_RecordServerResolvedActorAndOutcome_WithoutRosterOrSecrets` | A denied foreign roster request was logged with IDs and outcome only. The grant was logged with the server-resolved actor, and a forged body actor was ignored. No participant email or password appeared in security events. | VERIFIED (local) / BLOCKED—POLICY UNDECIDED | Retention and access policy for registrations and logs is not yet decided by a named privacy owner. |
| OPS-SUPPLY | Release maintainer | `dotnet list package --vulnerable --include-transitive` for both projects; CI artifact SHA-256 | 2026-12-08, source nuget.org: "no vulnerable packages" for `CampusEvents` and `CampusEvents.Tests`. | VERIFIED (2026-12-08) | Re-run on every release. Record the CI artifact digest after the first CI run on GitHub. |
| OPS-RECOVERY | DBA / operations / security owner | [`Operations-SOP.md`](Operations-SOP.md), [`Recovery-and-Incident-Response.md`](Recovery-and-Incident-Response.md) | Procedures are written. No restore rehearsal has been executed. | NOT VERIFIED | Run a restore to a separate database or a tabletop exercise, and approve RPO/RTO. |
| OPS-TIME | Product owner / deployment operator | `Services/ApplicationTimeProvider.cs`; setting `Application:TimeZoneId` (validated at startup); `ApplicationTimePolicyTests` | The mechanism is verified locally: conversion of the injected UTC clock, a server zone different from the app zone, DST spring-forward and fall-back, an unknown zone stopping startup, and registration on both sides of an exact start. No zone has been approved. | **BLOCKED—POLICY UNDECIDED** | The owner chooses the zone and the DST policy, then sets `Application__TimeZoneId` in App Service. See section 6. |
| OPS-ERROR | Application maintainer | `UseExceptionHandler("/Home/Error")`; `HomeController.Error` (500, no-store); `Views/Shared/Error.cshtml` | `UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDiagnostics`: 500, neutral page and link to Events, and no exception text, path or connection details. Direct `/Home/Error` also returns 500. | VERIFIED (local) | Re-check on the host in Lesson 10. |
| OPS-LOCK | Application maintainer | `Services/EventWriteLock.cs`, used by Publish, Organizer Cancel, Admin Cancel, Registration Cancel, Register, Edit and DeleteConfirmed | `LockedWriters_WaitForEventRowLock_AndDecideFromCommittedState`, 10 cases. A request was observed blocked in `sys.dm_exec_requests`. It decided from the state committed first. | VERIFIED (selected interleavings) | This covers the selected schedules, not every possible interleaving. |

## 2. Configuration inventory

| Configuration or asset | Development source | Production owner or source | Required review |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | User secrets (`dotnet user-secrets`, project `src/CampusEvents`) | App Service connection string / setting `ConnectionStrings__DefaultConnection`, owned by the deployment operator | Correct target, `Encrypt=True`, least-privilege runtime login |
| `SeedAccounts:*` | User secrets only (Lesson 4) | **Not deployed**. Seeding runs only when `IsDevelopment()`. | Confirm the Production environment never seeds |
| `ASPNETCORE_ENVIRONMENT` | `launchSettings.json` (Development) | App Service setting `Production` | Exception handler and HSTS active |
| `RateLimiting:AccountPost:PermitLimit` / `WindowSeconds` | Defaults 5 / 60 (code) | App Service setting if the owner approves other values | Shared-NAT fairness |
| `Application:TimeZoneId` | Not configured, so the host zone is used | App Service setting `Application__TimeZoneId` once approved (Windows ID, e.g. `Eastern Standard Time`, or an IANA ID) | BLOCKED—POLICY UNDECIDED; an invalid ID stops startup |
| Identity application cookie | `ConfigureApplicationCookie`: `HttpOnly`, `SecurePolicy=Always`, `SameSite=Lax`, 8 h sliding | Same code | Verify `Secure`/`HttpOnly`/`SameSite` on the host response |
| Data Protection key ring | Local user profile; `SetApplicationName("CampusEvents")` | App Service persists keys under `%HOME%\ASP.NET\DataProtection-Keys` for a single instance. Scale-out needs shared storage (Blob plus Key Vault) owned by the host security owner. | Keys survive restart; check sign-in continuity after a restart |
| Proxy / TLS / ports / SQL network | Kestrel on localhost | App Service front end terminates TLS. SQL firewall allows the client IP plus the Web App's outbound IPs only, **never** `0.0.0.0` or "Allow Azure services". | Only trusted forwarders; HTTPS only |

## 3. Privilege matrix

| Authority | CEMS responsibility | Privileges that belong elsewhere |
| --- | --- | --- |
| Application runtime SQL principal | Execute EF Core/Identity queries and writes for normal requests | Server administration, schema migration, unrestricted `db_owner`, `sa` |
| Migration/deployment SQL principal | Apply reviewed EF Core migration scripts during authorized releases, run by a human operator outside the web app | Everyday web request processing; never the app's identity at startup or in the deploy job |
| SQL Server instance administrator / DBA | Manage the instance, provision accounts, coordinate backups and restore | Automatic use as the application's connection identity |
| Identity/security authority | Approve privileged-user provisioning and role governance | Automatic equivalence with the CEMS Organizer or Administrator role |
| Data/privacy owner | Approve access to registration information, retention, disclosure and incident decisions | Authority merely because a person knows a database password |

The CEMS `Administrator` role is an **application** role. It is not SQL `sysadmin`. An Administrator can grant themself Organizer membership. That is logged as `OrganizerGrant` with the server-resolved actor and should be reviewed under the incident playbook.

## 4. Session, cookie and key-ring policy

- **Authentication ticket protection.** Tickets are protected by ASP.NET Core Data Protection. Password hashes stored by Identity serve a different purpose.
- **Cookie flags.** The cookie is `HttpOnly`, `Secure` (always), `SameSite=Lax`, with an 8-hour sliding expiration. The antiforgery cookie keeps the framework defaults.
- **Key loss.** If the host loses the key ring on restart, users must sign in again. The Lesson 10 check is: sign in, restart the Web App, then reload a protected page.
- **Forwarded headers.** These are not enabled. App Service forwards the scheme through its own front end. Do not trust client-supplied `X-Forwarded-For` headers.

## 5. Data exposure inventory

| Data or association | Used for | Ordinary authorized audience | Exposure and retention question |
| --- | --- | --- | --- |
| `ApplicationUser.DisplayName` and `Email` | Account display, sign-in, roster | Account holder; permitted Organizer roster; Administrator user list | Screenshots and exports must not retain real participant details. Tests use `example.test` addresses only. |
| Identity role membership and login state | Authorization | Server; Administrators | Failed logins are logged as `Login`/`Failed`/`FailedLockedOut` without the submitted email |
| `Event.OrganizerId` | Ownership decisions | Server authorization; management views | Not rendered publicly; appears in security events as an identifier only |
| `Registration` user–Event association and timestamp | Capacity, My Registrations, roster | Participant (own); authorized Organizer | Retention after an Event: **policy undecided** (privacy owner) |
| Administrator role-management actions | Privilege assignment | Administrators; incident reviewers | `OrganizerGrant`/`OrganizerRemove` events: who reviews them and how often is not decided |
| SQL backups, diagnostics, student evidence | Recovery, verification | Designated operators | Encrypted storage and disposal: host decision |

**Security-event schema.** Events are emitted with `ILogger`, using structured fields:
`Security action {Action} by {ActorId} on {TargetType}/{TargetId}: {Outcome}; trace {TraceId}`

| Action | Where it is emitted | Outcomes |
| --- | --- | --- |
| `OrganizerGrant`, `OrganizerRemove` | `AdminUsersController` | `Succeeded`, `Failed`, `DeniedNotFound` |
| `AdminEventCancel` | `AdminController.CancelEvent` | `Succeeded`, `RefusedStatus`, `RefusedStarted`, `DeniedNotFound` |
| `RosterAccess` | `EventsController.Registrations` | `DeniedNotFoundOrForeign`, `SucceededDualRoleForeign` |
| `Login` | `AccountController.Login` (warning level) | `Failed`, `FailedLockedOut` |

Timestamps come from the logging provider, in UTC on App Service. Rosters, emails, passwords, cookies and connection details are never logged.

## 6. Application-time policy — BLOCKED—POLICY UNDECIDED

**What is implemented (Lesson 9).**

- **Same clock everywhere.** Every eligibility decision uses the injected `TimeProvider` through `GetLocalNow()`. Nothing uses `DateTime.Now`.
- **Configurable zone.** `ApplicationTimeProvider` keeps the UTC clock but interprets local wall-clock time in the configured `Application:TimeZoneId`. That is equivalent to `TimeZoneInfo.ConvertTime(GetUtcNow(), zone)`.
- **Startup validation.** The identifier is validated when the app starts. An unknown zone stops startup instead of silently using the server zone.
- **Unconfigured behaviour.** With no setting, the host zone is used. App Service defaults to UTC.
- **Storage.** Event times are wall-clock `datetime2` values with no offset.

**Tests.** `ApplicationTimePolicyTests` covers 9 cases with a fixture zone:

- conversion that ignores a UTC+09 "server" zone;
- DST spring-forward (02:00–02:59 does not exist) and fall-back (01:30 occurs twice);
- unknown-zone validation, and startup failure;
- registration allowed one second before the exact start, and refused at the start.

The fixture zone is "Eastern Standard Time". It is a test fixture only, not an approved CEMS zone.

**What is undecided.** No institutional zone or DST policy has been approved, and I have not invented one. A wall-clock start that falls in a skipped or repeated hour is stored as entered, and is compared using the zone's rules at decision time.

**Required decision** (product owner and deployment operator):

1. Approve the zone identifier.
2. Approve the policy for ambiguous and skipped local times. The options are to reject such inputs in Event validation, or to accept the zone's standard interpretation.
3. Set `Application__TimeZoneId` in App Service.
4. Re-run the eligibility checks on the host (Lesson 10).

## 7. Static assets

- `MapStaticAssets()` and `.WithStaticAssets()` are retained.
- `UseStaticFiles()` is also present (inherited from Lesson 1) and is placed before routing.
- Fingerprinted URLs and compression on the real host are pending (NOT EXECUTED; Lesson 10).

## 8. Release-readiness decision

| Control | Responsible owner | Evidence/location | Decision or outstanding action |
| --- | --- | --- | --- |
| HTTP/account abuse control | Application maintainer | `HardeningHttpTests`; section 1 | Lab budget implemented; production budget awaits approval |
| Application and SQL privileges | Deployment operator / DBA | Section 3 | Runtime vs migration principals to be created in Lesson 10 |
| Authentication sessions and key ring | Host security owner | Section 4 | Restart continuity check on the host |
| Participant information | Data/privacy owner | Section 5; security-event test | Access and retention policy undecided |
| Database recovery | DBA/backup operator | `Recovery-and-Incident-Response.md` | RPO/RTO not approved; rehearsal not executed |
| Incident response | Security/operations owner | Playbook in `Recovery-and-Incident-Response.md` | Escalation contacts to be named by the institution |

## 9. Lesson 10 deployment controls (2026-12-08)

| Control | Implementation | Status | Next action (owner) |
| --- | --- | --- | --- |
| CI gate before deploy | `cems-deploy-azure.yml`: `deploy` `needs: ci`; downloads that run's artifact; SHA-256 check | IMPLEMENTED—UNVERIFIED | First GitHub run; failing-branch demonstration (release maintainer) |
| OIDC deployment identity | `azure/login@v3` with `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`; `id-token: write` only on `deploy` | IMPLEMENTED—UNVERIFIED | Deployment Center user-assigned identity scoped to the Web App (student operator) |
| Free-tier cost guards | Bicep `F1`/`Free`, `useFreeLimit: true`, `AutoPause`; no paid add-ons | IMPLEMENTED—UNVERIFIED | Confirm "Free" in each Portal summary (student operator) |
| SQL network | No firewall rules in IaC; checklist: client IP plus Web App outbound IPs only; never `0.0.0.0` or Allow Azure services | BLOCKED—HOST NOT SPECIFIED | Checklist §3 |
| Runtime vs migration principals | `create-runtime-user.sql` (reader + writer only); migration by the SQL admin from the operator machine; none in the app or deploy job | IMPLEMENTED—UNVERIFIED | Checklist §4 |
| First Administrator | `--bootstrap-administrator` console mode (`AdministratorBootstrap`); refuses once an Administrator exists; no HTTP endpoint; Development seeding stays Development-only | VERIFIED (local: 7 tests; CLI exit code 2 without credentials) | Run on Azure (checklist §7) |
| Key ring after restart | App Service persists keys for a single F1 instance | NOT VERIFIED | Restart check on the host (checklist §8) |
| Live acceptance (AC-012) | — | **PENDING** | Checklist §8 |

