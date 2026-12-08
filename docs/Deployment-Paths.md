# CEMS — Deployment paths and repository artifacts (Lesson 10)

One resource group, one database, one Web App. The four paths are different ways to operate the **same** environment, not four environments.

| Path | Repository artifacts | Human steps | Status |
| --- | --- | --- | --- |
| Manual | `scripts/New-MigrationArtifacts.ps1`, `infrastructure/sql/create-runtime-user.sql`, `scripts/Bootstrap-Administrator.ps1`, local `dotnet publish` + `certutil` (see `Operations-SOP.md`) | Portal provisioning, migration, `az webapp deploy --type zip` | Artifacts ready; NOT EXECUTED |
| Hybrid | `.github/workflows/cems-ci.yml` (reusable), `.github/workflows/cems-deploy-azure.yml` (`needs: ci`, artifact SHA-256 check, OIDC, `webapps-deploy@v3`, `/Events` smoke test) | Portal provisioning; Deployment Center OIDC; delete the generated workflow; set `AZURE_WEBAPP_NAME` | Artifacts ready; NOT EXECUTED |
| Automated | `infrastructure/main.bicep`, `.github/workflows/cems-provision-azure.yml` (manual dispatch, `infrastructure` environment, validate + what-if, `apply` input), migration bundle scripts | Bootstrap the provisioning OIDC identity, the protected environment and its secrets; approve cost | **PARTIAL.** Firewall reconciliation and the protected migration job are candidate steps, as the lesson itself marks them |
| AI agent-assisted | The task text below, plus this repository's docs as context | Connect the agent to GitHub; review every PR; dispatch the workflows yourself | Not executed; optional |

## Manual ZIP deployment (operator)

Run each step from the repository root, after the tests pass:

```powershell
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
```

```powershell
tar -a -cf .\artifacts\cems-release.zip -C .\artifacts\CampusEvents-Release .
```

```powershell
certutil -hashfile .\artifacts\cems-release.zip SHA256
```

```powershell
az login
```

```powershell
az account set --subscription "Azure for Students"
```

```powershell
az webapp deploy --resource-group rg-cems-<alias> --name <app-name> --src-path .\artifacts\cems-release.zip --type zip
```

Disable the push-triggered deploy workflow while you do this, so that two releases cannot race.

## Automated path: GitHub configuration it expects

Create a protected GitHub environment named **`infrastructure`** with a required reviewer. Give it:

- **Secrets:** `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`. These belong to a separate provisioning identity whose role is limited to the resource group. Also `SQL_ADMIN_PASSWORD`.
- **Variables:** `AZURE_RESOURCE_GROUP`, `AZURE_WEBAPP_NAME`, `AZURE_SQL_SERVER`, `SQL_ADMIN_NAME`, and `AZURE_WINDOWS_RUNTIME` = `v10.0`.

Then run it in two passes:

1. Run **CEMS Infrastructure** with `apply` unchecked. Review the validate and what-if output.
2. Re-run the same commit with `apply` checked.

Normal releases never re-provision.

## AI agent-assisted path: task text

Give this to the agent (for example Codex Web) with the repository connected. Never attach credentials.

```text
Deploy the existing CEMS application to the approved Azure for Students environment
through GitHub Actions. Inspect the repository and preserve its accepted architecture,
SRS contracts, tests and existing Lesson 9 CI quality gate.

Implement reproducible Bicep provisioning, protected OIDC authentication, restrictive
SQL networking, distinct runtime and migration authorities, reviewed EF migrations,
artifact integrity checks, serialized deployment and live smoke verification.

Use only approved free resource tiers. Stop for missing permissions, unavailable free
offers, destructive changes, new charges or unresolved production bootstrap/time/key
policies. Never expose credentials or disable security/tests to obtain a passing run.

Create a reviewable pull request with complete scripts, workflow files, README and SOP
changes. Identify any unexecuted checks. After human approval, use the authorized
GitHub Actions runs to provision and deploy; if you cannot dispatch or inspect a run,
state exactly which operator action or evidence is needed. Correct observed failures.

Return the deployed URL, commit SHA, workflow URLs, artifact digests, schema version,
resource inventory, actual test results, cost assumptions and remaining limitations.
```

Review checklist for the agent's PR:

- [ ] Free tiers are unchanged (F1, `useFreeLimit`).
- [ ] `id-token: write` appears only on the deploy and provision jobs.
- [ ] No `0.0.0.0` firewall rule.
- [ ] No migration runs in the web app or the deploy job.
- [ ] Tests are not skipped.
- [ ] No secret appears in an output, a log or a commit.

## Authority boundaries (never merge them)

| Authority | Who holds it | What it may do |
| --- | --- | --- |
| Azure SQL server administrator | You (stored in your password manager) | Create users, apply reviewed migrations |
| Migration operator | You, from your own machine, with a temporary firewall rule | Run the reviewed script or bundle |
| `cems_runtime` | The Web App (App Service setting) | DML only (`db_datareader`, `db_datawriter`) |
| CEMS Administrator role | The bootstrapped account, then other approved accounts | Application administration only |
| GitHub OIDC deployment identity | `cems-deploy-azure.yml` on `main` | Deploy files to this Web App only |
