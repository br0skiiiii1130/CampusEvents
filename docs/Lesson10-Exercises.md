# Lesson 10 — Exercise answers

Status of execution: written 2026-12-08 against this repository's artifacts. No Azure resource was created by the agent, so every live observation below is marked **NOT EXECUTED** until you perform the matching step in `Human-Deployment-Checklist.md`.

## Exercise 1 — Compare deployment approaches

| Path | Provisions | Migrates | Deploys | Verifies | Advantage | Limitation |
| --- | --- | --- | --- | --- | --- | --- |
| Manual | Operator in the Portal (checklist §1–5) | Operator, as SQL admin, runs the reviewed idempotent script (§4) | Operator runs `az webapp deploy` with the tested ZIP | Operator browser checks (§8) | Every operation is visible and understood | Slow, easy to skip a step, no enforced test gate |
| Hybrid | Operator in the Portal | Operator (same as manual) | `cems-deploy-azure.yml` on push to `main`, after `needs: ci` | Pipeline smoke curl, then operator browser checks | The tested artifact is the deployed artifact; OIDC means no stored secret | The Portal setup is still manual and unrepeatable |
| Automated | `cems-provision-azure.yml` + `infrastructure/main.bicep` (validate → what-if → apply) | A protected migration job using a migration bundle (candidate step; **PARTIAL**) | Same deploy workflow | Pipeline smoke test, then operator acceptance | Repeatable; reviewable diffs; detects drift | Needs Entra/role-assignment rights and protected environments; scripts must be proven idempotent |
| AI agent-assisted | The agent authors or revises Bicep, workflows and scripts in a PR | Same pipeline, after human approval | Same pipeline | Human reviews the diff and the run evidence | Speeds up authoring and fixing pipeline code | The agent gets no Azure authority; output can be subtly unsafe, so every line needs review |

**Why typing an Azure CLI command is not automation.** `az webapp deploy` typed by a person is still a manual release. The person chooses when it runs, which file is sent, and whether the tests ran first. Nothing *enforces* the order. In the pipeline, `needs: ci` makes deployment impossible unless the SQL test job succeeded on the same commit. The deploy job downloads that run's artifact and checks its SHA-256 before uploading it. The automation is the *enforced* dependency and reproducibility, not the use of a CLI.

## Exercise 2 — Diagnose a blocked release

**Reproduction.** See `Human-Deployment-Checklist.md` §9. A disposable branch `demo/ci-blocks-release` flips one assertion in `RegistrationServiceTests`, and a pull request to `main` runs **CEMS CI**.

**Expected failure path:**

1. The step "Run real SQL Server relational and HTTP tests" exits non-zero (`DraftEvent_IsUnavailable` and `CancelledEvent_IsUnavailable` fail).
2. Because a step failed, later steps do not run. "Publish", "Package Release artifact and record SHA-256" and "Upload Release artifact" are skipped, so no `cems-release-<sha>` artifact exists. The TRX is still uploaded, because that step uses `if: always()`.
3. On `main`, `cems-deploy-azure.yml` has `deploy: needs: ci`. A failed `ci` job leaves `deploy` **skipped**: no OIDC token is requested and nothing is uploaded to Azure. Even a manual re-run of only `deploy` has no artifact to download, and the SHA-256 check would fail.
4. **Fix:** revert the assertion, push, and confirm CI is green. Close the demo PR without merging.

**Equivalent for a migration failure.** In the automated path, the migration job sits between CI and deploy: `deploy: needs: [ci, migrate]`. If the bundle exits non-zero, `Invoke-MigrationBundle.ps1` throws "Block application promotion", and the job fails, so `deploy` is skipped. The live database keeps its previous schema. Our scripts apply only idempotent, additive migrations, and EF wraps each migration in a transaction. Diagnose with the target name, `__EFMigrationsHistory`, the firewall rule and the identity, never by pointing the tests at the live database.

Observed run: **NOT EXECUTED** (needs the GitHub Actions run; record its URL here).

## Exercise 3 — Review an AI-generated infrastructure change

Three lines in `infrastructure/main.bicep` / the workflows that control cost, permissions or secrets:

1. **Cost:** `sku: { name: 'F1', tier: 'Free' }`, plus `useFreeLimit: true` with `freeLimitExhaustionBehavior: 'AutoPause'`.
   - If an agent "fixed" a failing deployment by changing `F1` to `B1`, or by deleting `useFreeLimit`, it would silently create billable resources.
   - Review rule: reject any diff that touches these lines unless there is written cost approval.
2. **Permissions:** `id-token: write` appears **only** on the `deploy` job (and on the manually dispatched `provision` job behind the protected `infrastructure` environment). The CI job has `contents: read` only.
   - Unsafe variants to reject: workflow-level `id-token: write`, running deploy on `pull_request`, or granting the OIDC identity subscription-wide Contributor or Owner.
   - Correct scope: Website Contributor on the single Web App.
3. **Secrets:** `@secure() param sqlAdminPassword string`, with no output that echoes it. The provision step passes it through `env:` and never uses `set -x`.
   - Unsafe variants to reject: an `output` that contains a connection string, a password written into `appSettings` in Bicep, or the password passed as a visible command-line argument.

**One proposed correction.** The Lesson 10 Bicep has no firewall rules, which is correct; adding `0.0.0.0` "AllowAllWindowsAzureIps" would be a regression. If an agent added it to "make the app connect", replace it with one `Microsoft.Sql/servers/firewallRules` per Web App outbound IP, read from `app.properties.outboundIpAddresses`. Verify without paying anything: `az bicep build` (local, free), then `az deployment group what-if`, which previews only and creates nothing. Check that the what-if lists only per-IP rules and no `0.0.0.0` range.

## Exercise 4 — Rehearse recovery

**Recovery checklist:**

1. **Previous release.** Find the last good CI run for the previous commit and its `cems-release-<sha>` artifact (retained 14 days). Re-verify the SHA-256 against the value recorded in `Operations-SOP.md`.
2. **Schema compatibility.** Compare `__EFMigrationsHistory` in the database with the migrations in the previous commit. CEMS migrations so far are additive, so older code can run against the newer schema as long as no later migration dropped a column the old code needs. If one did, rollback must go *forward* with a fix instead.
3. **Backup.** Azure SQL keeps automatic backups that support point-in-time restore (the free offer includes 32 GB of backup storage). Restore to a **new** database name (`cemsdb-restore-<date>`), never over `cemsdb`.
4. **Read back** from the restored copy: Events by status, Registrations no greater than capacity, Identity users and roles, Category references, and the latest migration.
5. **Repoint** if the data owner approves, through App Service settings. Record the data lost between the recovery point and the incident.

**Why replacing the ZIP does not undo migrations.** The ZIP holds only application binaries. Migrations change the database, which lives independently in Azure SQL. Redeploying an older ZIP leaves the newer schema and all rows exactly as they are. A destructive migration (dropped column or table) can be undone only by a forward fix or a database restore, never by a binary rollback.

Rehearsal: **NOT EXECUTED.** Perform it in an isolated restore target after deployment, or run it as a tabletop exercise, and record the operators, date and observations in `Recovery-and-Incident-Response.md`.
