# CEMS — Deployment standard operating procedure (SOP)

This SOP covers a **repeated, approved** release of CEMS. The Azure-specific steps are in [`Human-Deployment-Checklist.md`](Human-Deployment-Checklist.md), and the four delivery paths are in [`Deployment-Paths.md`](Deployment-Paths.md). Keep secret values out of this file and out of the change record.

## Stages

| Stage | Operator action | Required handoff information |
| --- | --- | --- |
| Approve | Confirm the change owner, reviewer, target environment and deployment window. Confirm the CI run on `main` is green. | Approval, release commit SHA, CI run URL, artifact SHA-256 |
| Preflight | Confirm the SQL target identity (server and database names, not credentials). Check the current migration state with `dotnet ef migrations list` against a script, never from the web app. Confirm the protected App Service settings exist, the runtime principal is least-privilege, and a recovery point exists (automatic backups, or an on-demand export). | Configuration/privilege references, backup timestamp, recovery owner |
| Change | Apply the reviewed **idempotent** migration script with the *migration* identity, run by a human operator outside the web app. Then promote the approved Release artifact (the ZIP whose SHA-256 matches the CI summary). | Ordered steps, command/environment, change record |
| Verify | Check startup. `GET /Events` returns 200. Sign in as Participant, Organizer and Administrator and walk their workflows. Check that role permissions are refused where expected and that records persist after a refresh. | Smoke-test outcomes, schema version (`__EFMigrationsHistory`), correlation IDs |
| Respond | If promotion fails, choose to redeploy the previous artifact, recover the database, or escalate. A binary rollback restores code only, never rows removed by a destructive migration. | Trigger, responsible operator, preserved evidence, communications |

## Building and identifying a Release locally

From the solution root:

```cmd
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
tar -cf .\artifacts\CampusEvents-Release.tar -C .\artifacts\CampusEvents-Release .
certutil -hashfile .\artifacts\CampusEvents-Release.tar SHA256
```

`artifacts/`, `*.zip` and `*.tar` are ignored by Git. Never commit a package.

## CI-produced Release (preferred)

The workflow is `.github/workflows/cems-ci.yml`. It runs on pull requests to `main`, on manual dispatch, and as a reusable workflow. It:

1. restores the packages;
2. builds in Release;
3. runs the full SQL Server LocalDB test suite and uploads TRX results;
4. publishes the app;
5. zips the output to `cems-release.zip` and writes its SHA-256 to the job summary;
6. uploads the ZIP as artifact `cems-release-<commit sha>`.

A failing test stops the job before the Release artifact is published.

## Release record

| Field | Value |
| --- | --- |
| Source commit | *record at release* |
| CI run URL | *pending — first GitHub Actions run* |
| Test counts (discovered / passed / failed / skipped) | Local, 2026-12-08: see `Project1-Traceability.md`, Lesson 9 |
| Release ZIP SHA-256 | *pending — copied from the CI job summary* |
| Approver / operator | *named at release time* |
| Go / no-go decision | *pending* |

## Go / no-go checklist

- [ ] CI is green on the release commit; the TRX shows 0 failed tests.
- [ ] The artifact SHA-256 matches the CI summary.
- [ ] The runtime and migration SQL identities are distinct; the runtime identity is not `db_owner` or `sa`.
- [ ] Secrets exist only in App Service settings; no Development seed credentials are on the host.
- [ ] HTTPS-only is enabled; the cookie is `Secure`/`HttpOnly`; there is a plan for the Data Protection key ring.
- [ ] The SQL firewall allows only the operator client IP and the Web App outbound IPs.
- [ ] The backup or recovery point is confirmed and the recovery owner is named.
- [ ] Every open control in `Production-Readiness.md` has an owner and a planned resolution.

## Lesson 10 — Azure delivery

**Selected path: hybrid.** Provisioning is done in the Portal, migration by a human operator, and deployment by GitHub Actions after CI.

- The manual path's artifacts are ready.
- The automated path is **PARTIAL**: Bicep and the provisioning workflow exist, but firewall reconciliation and the protected migration job are still candidate steps.
- The AI-assisted path is optional.

| Field | Value |
| --- | --- |
| Release commit | `d28a47e83cde6ace8e1e2bedd1a6f6388acad3d9` (first live deployment, 2026-12-08). Release ZIP SHA-256 `F25215AA91053573D8B4F5D6C21DC8A91DB73F6DA91B760F88C9E454B813E087`. |
| Local test result | 2026-12-08: see `Project1-Traceability.md`, Lesson 10 |
| Migration artifacts | `artifacts/cems-idempotent.sql` (4 migrations, ending `20261208045009_EnforceCategoryNameUniqueness`) and the `cems-migrate` bundle. Generated locally; digests are recorded at release time by `New-MigrationArtifacts.ps1`. |
| CI run URL / Release ZIP SHA-256 | First CI run: https://github.com/br0skiiiii1130/CampusEvents/actions/runs/47999053376 (commit `f3c2b16`, success). The SHA-256 is in that run's job summary. Copy it here for the release you deploy. |
| Deploy run URL / live URL | [https://github.com/br0skiiiii1130/CampusEvents/actions/runs/48041966826](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/48041966826) (first attempt failed at OIDC sign-in: GitHub issues the immutable-ID subject `repo:br0skiiiii1130@275578212/CampusEvents@1487955126:ref:refs/heads/main`. The federated credential subject was updated, then the deploy job was re-run and succeeded.) Live: <https://nicos-cems-eag7a2b2e0h9guht.westus-01.azurewebsites.net> |
| First Administrator (2026-12-08) | Created by the operator with `scripts/Bootstrap-Administrator.ps1` (console-only `--bootstrap-administrator`, runtime connection, hidden prompts) from the operator's IP, which was temporarily allowed. A test account was then granted Organizer through Administration → Users. The operator's client IP firewall rule was removed afterwards; only the 22 Web App outbound IP rules remain. |
| Known behavior | Free-offer SQL auto-pause: the first request after an idle period took 31.8 s and returned 500 (a SQL connection timeout while the database resumed). Later requests took about 0.9 s. Warm up `/Events` before demos. |
| Azure resources (2026-12-08) | Resource group `rg-cems-nico`. Web App `nicos-cems`: Windows, **Free F1**, **West US**. Azure SQL `cemsdb`: free offer (auto-pause), **France Central**. The regions differ because the Azure for Students policy allows only westus, francecentral, canadacentral, brazilsouth and northcentralus; SQL server creation was refused in the US/Canada regions, and F1 quota was 0 in France Central. Expect about 100 ms of extra latency per query. The app has a randomized "secure unique default hostname", so the deploy smoke test uses the URL reported by `webapps-deploy`. |
| Deployment identity (2026-12-08) | User-assigned identity `oidc-msi-9a4a`, with **Website Contributor scoped to the `nicos-cems` Web App only**. Deployment Center created the identity and role assignment, then failed ("role assignment already exists" on retry) before adding the workflow and secrets. The operator finished it by hand: federated credential `github-campusevents-main` (issuer `https://token.actions.githubusercontent.com`, subject updated to the immutable-ID form `repo:br0skiiiii1130@275578212/CampusEvents@1487955126:ref:refs/heads/main`, audience `api://AzureADTokenExchange`), plus the GitHub secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` and the variable `AZURE_WEBAPP_NAME`. No client secret and no publish profile exist. No Deployment Center workflow file was committed. |
| Schema version on Azure SQL | 2026-12-08: 4 rows in `__EFMigrationsHistory`, ending `20261208045009_EnforceCategoryNameUniqueness`. Applied by the SQL admin through the portal Query editor. `cems_runtime` created with `db_datareader` and `db_datawriter` only. |
| Go / no-go | **NO-GO** until checklist steps 1–7 are complete and the go/no-go list above is ticked |

### Release order (hybrid)

1. Merge to `main`. **CEMS Azure Deploy** then runs in this order:
   1. the `ci` job (LocalDB tests, ZIP, SHA-256);
   2. `deploy`, which downloads that run's ZIP, verifies its SHA-256, signs in with OIDC, deploys, and runs the `/Events` smoke test.
2. If the commit contains a **new migration**: before merging, the operator generates and reviews the idempotent script and applies it as the SQL admin (checklist §4). Older code keeps working against an additively migrated schema.
3. Record the run URLs, ZIP SHA-256, deployed commit and smoke result in the table above. Then do the live checklist (checklist §8).

### Rollback

- **Code:** re-run **CEMS Azure Deploy** for the previous good commit with `workflow_dispatch` on that commit, or manually deploy the previous run's ZIP after re-verifying its SHA-256.
- **Data:** a code rollback never reverts schema or rows. Use `Recovery-and-Incident-Response.md` (point-in-time restore to a new database).

