# CEMS — Human deployment checklist (Lesson 10)

These steps need **your** Azure account, your GitHub repository settings, or a decision only you can make. The agent prepared every repository artifact but did **not** create Azure resources, spend money, or touch a live database.

Rules for every step:

- Never paste a password, connection string, token or subscription ID into GitHub, a commit, a screenshot, a recording or a chat.
- **Stop** if any wizard shows a charge you did not approve.

Placeholders used below. Replace each with your own value, and keep the values private:

| Placeholder | Meaning |
| --- | --- |
| `<alias>` | short lowercase student alias |
| `<region>` | approved region available for both App Service and Azure SQL |
| `<sql-server>` | globally unique SQL logical server name |
| `<app-name>` | globally unique Web App name |

---

## 1. Confirm the subscription, set a budget, choose a region

1. Open <https://azure.microsoft.com/free/students/> → **Start free**. Verify with your institutional identity.
2. In <https://portal.azure.com> open **Subscriptions**. The name must be **Azure for Students**, not **Azure for Students Starter**, and its status must be Active. Starter is excluded from the free SQL offer: **stop** if it is all you have, and ask your instructor for an approved host.
   - **Fallback note.** Vercel cannot host this app, because it has no ASP.NET Core runtime and no SQL Server. If Azure for Students is impossible, ask the instructor to approve a container host that runs .NET 10 (for example Render or Fly.io) plus a managed SQL Server database. That would need a Dockerfile and its own checklist, which are **not** prepared here. Do not switch hosts without instructor approval.
3. **Cost Management → Budgets → Add**: monthly budget **$10** with alerts at **$5** and **$10**. Alerts warn you; they do not cap spending.
4. Choose one `<region>` where **both** Web App F1 and Azure SQL free offer are available. Write it down.

## 2. Resource group, SQL logical server and the free `cemsdb`

1. **Resource groups → Create**:
   - Subscription: Azure for Students.
   - Name: `rg-cems-<alias>`.
   - Region: `<region>`.
   - Then **Review + create → Create**.
2. **SQL databases → Create**, with these settings:

   | Setting | Value |
   | --- | --- |
   | Resource group | `rg-cems-<alias>` |
   | Database name | `cemsdb` |
   | Server | **Create new** → name `<sql-server>`, region `<region>` |
   | Authentication | **SQL authentication** |
   | Admin login | Not `sa`, and not the app account, e.g. `cemsadmin` |
   | Admin password | A strong password, stored in your password manager |

3. **Compute + storage**: pick **Free offer / Free database** and confirm:
   - General Purpose serverless;
   - 100,000 vCore-seconds, 32 GB data and 32 GB backup per month;
   - **"Auto-pause the database until next month"** when the allowance is used up.

   **STOP if no free offer is shown**, or if the summary shows a monthly charge. Do not pick Basic, Standard or ordinary serverless.
4. **Networking**:
   - Connectivity: **Public endpoint**.
   - Access: **Selected networks**.
   - **"Allow Azure services and resources to access this server": NO.**
5. **Additional settings**: data source **None** (an empty database). Then **Review + create**, check the subscription, region and "free" status, and select **Create**.
6. Record the server FQDN `<sql-server>.database.windows.net`. Never record the credentials anywhere.

## 3. SQL firewall: your client IP plus the Web App outbound IPs only

1. Open the SQL server → **Networking** → **Public access: Selected networks** → **Add your client IPv4 address** → **Save**.
2. After step 5 has created the Web App, open the Web App → **Properties**, copy **every** address under **Outbound IP addresses**, and add one rule per IP on the SQL server's Networking page.
3. **Never** add `0.0.0.0` or a broad range, and never enable "Allow Azure services".
4. When the migration and bootstrap work is finished, **delete your client IP rule**. Add it back temporarily only when you need it again.

## 4. Apply the reviewed migration as the SQL admin, then create `cems_runtime`

Run these on your own machine, from the repository root, on the release commit.

1. Generate the reviewed artifacts. This never touches a database:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\New-MigrationArtifacts.ps1
   ```

2. Open `artifacts\cems-idempotent.sql` and review it. Expect the Identity tables, `Categories` (with unique index `IX_Categories_Name`), `Events` (with check constraints), `Registrations` (with unique `(UserId, EventId)`), and `__EFMigrationsHistory`.
3. Apply it with **one** of the following, connected as the **SQL admin** to `cemsdb`:
   - **Option A.** In the portal, open `cemsdb` → **Query editor**, sign in as the SQL admin, paste the reviewed script and run it.
   - **Option B.** Run the bundle. It prompts for the admin connection string without showing it, and refuses to run on a digest mismatch:

     ```powershell
     powershell -ExecutionPolicy Bypass -File .\scripts\Invoke-MigrationBundle.ps1 -ExpectedSha256 <digest from artifacts\cems-migrate.exe.sha256>
     ```

4. In the Query editor, still as the SQL admin, open `infrastructure/sql/create-runtime-user.sql`. Replace the placeholder with a **new** strong password inside the editor only, then run it. The verification query must list exactly `db_datareader` and `db_datawriter`.
5. Confirm the schema version:

   ```sql
   SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;
   ```

   It should show 4 rows, ending with `..._EnforceCategoryNameUniqueness`.

## 5. Windows F1 Web App and production settings

1. **App Services → Create → Web App**:

   | Setting | Value |
   | --- | --- |
   | Resource group | `rg-cems-<alias>` |
   | Name | `<app-name>` |
   | Publish | **Code** |
   | Runtime stack | **.NET 10 (LTS)** |
   | Operating system | **Windows** |
   | Region | `<region>` |
   | App Service plan | Create new, **Free F1** |

   Confirm that the plan really says **Free F1** before creating. Leave Application Insights **disabled** (it is paid).
2. Web App → **Settings → Configuration → General settings**: **HTTPS Only = On**, **Minimum TLS = 1.2**, **FTP state = Disabled**.
3. Web App → **Settings → Environment variables → App settings**. Add:

   | Name | Value |
   | --- | --- |
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__DefaultConnection` | `Server=tcp:<sql-server>.database.windows.net,1433;Initial Catalog=cemsdb;User ID=cems_runtime;Password=<runtime-password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;` (the **runtime** user, never the admin) |

   Optional, only after the time policy is approved: set `WEBSITE_TIME_ZONE` or `Application__TimeZoneId`. See `docs/Production-Readiness.md` §6.
4. **Apply** and let the app restart. Then do step 3.2 (outbound IPs → SQL firewall).

## 6. Deployment Center: GitHub + OIDC (user-assigned identity)

1. Make sure `main` contains `.github/workflows/cems-ci.yml` and `.github/workflows/cems-deploy-azure.yml`.
2. Web App → **Deployment Center**:
   - Source **GitHub**: authorize, choose repository `CampusEvents`, branch **main**.
   - Build provider **GitHub Actions**.
   - Authentication **User-assigned identity (OpenID Connect)**. Not basic authentication or a publish profile.
   - **Save**.
3. Azure commits an **auto-generated workflow** to `main`, usually `.github/workflows/main_<app-name>.yml`. Delete it:

   ```powershell
   git pull
   git rm .github/workflows/main_*.yml
   git commit -m "Remove Deployment Center generated workflow (CEMS CI/CD gate is used instead)"
   git push
   ```

   That workflow deploys **without** the SQL tests.
4. GitHub → **Settings → Secrets and variables → Actions**:
   - Secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` must exist; Deployment Center creates them. There must be **no** client secret and no publish profile.
   - Under **Variables**, add `AZURE_WEBAPP_NAME` = `<app-name>`: the resource name, not the URL.
5. Check the federated credential. Azure → the user-assigned identity → **Federated credentials** must trust exactly `repo:<owner>/CampusEvents:ref:refs/heads/main`, or the immutable-ID format GitHub actually issues. Its role must be scoped to **this Web App** (Website Contributor), not the subscription.
6. Optional: GitHub → **Settings → Rules**: require the **CEMS CI** status check before merging to `main`.
7. Push or merge to `main`. Then **Actions → CEMS Azure Deploy** should run CI, then deploy, then the `/Events` smoke test passes. Copy into `docs/Operations-SOP.md`:
   - the run URL;
   - the deployed commit;
   - the ZIP SHA-256 from the job summary.

## 7. Bootstrap the first Administrator

The Development seeder never runs in Production. Use the console-only bootstrap mode instead. It has no web endpoint, and it refuses to run once any Administrator exists.

1. Temporarily add your client IP to the SQL firewall (step 3.1).
2. From the repository root, on the deployed commit:

   ```powershell
   dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
   ```

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\Bootstrap-Administrator.ps1 -Email <your-admin-email>
   ```

   It prompts, without showing your input, for the **runtime** connection string and a new Administrator password.
3. Exit code 0 means success. A message saying an Administrator already exists means bootstrap was already done. Sign in at `https://<app-name>.azurewebsites.net/Account/Login`.
4. Remove your client IP firewall rule.
5. Grant Organizer access to a test account through **Administration → Users**. That page is audited by `OrganizerGrant` security events.

## 8. Live verification and midterm demo

Use only fictional, disposable accounts and Events. Record the URL, commit SHA, CI/CD run URL, schema version and observed results in `docs/Project1-Traceability.md` (AC-008, AC-010, AC-012, UC-001–UC-008) and in `docs/Operations-SOP.md`.

- [ ] Open `https://<app-name>.azurewebsites.net/Events` in a fresh browser. Verify HTTPS and that public Published upcoming Events are visible. Search, Category filtering and 10/25/50 paging must work.
- [ ] As a Participant: register an account, log in, make one successful Registration, open **My Registrations**, then refresh. The registration and the remaining capacity must persist.
- [ ] An ordinary Organizer cannot view a foreign owner's roster (404). The Organizer+Administrator account **can**. The Administrator-only account has `/Admin/Events` but no roster link.
- [ ] As Administrator: perform a Category operation and an Organizer role grant, and cancel another owner's future Published Event. The owner must be preserved, and the rows must persist across a refresh.
- [ ] Produce one controlled refusal, for example registering for a full Event, or editing capacity below the current count. Confirm that no confidential data and no partial write appears.
- [ ] **Restart** the Web App (Overview → Restart), or redeploy. A previously created Event and Registration must still be there. Check whether you stay signed in (Data Protection key ring).
- [ ] Look at the Log stream and deployment logs. Confirm there are no connection strings, passwords, cookies or participant emails.
- [ ] Optional but recommended: log in with a wrong password 5 times on a test account, and see the generic message plus the temporary lockout.

**Midterm demo outline** (about 10 minutes):

1. Show the live catalog and Details pages. Explain the request path: browser → MVC route → controller → EF Core → Azure SQL → Razor view.
2. Walk through the Participant workflow: register, then My Registrations, then cancel. Explain the Event-row lock (`UPDLOCK, HOLDLOCK`) that prevents overbooking.
3. Walk through Organizer lifecycle and the roster. Show the foreign-owner refusal.
4. Show Administrator oversight, role grant and Category rules.
5. Show the tested release. Open the green CI run, its TRX and the SHA-256, then the deploy run's `needs: ci` gate and its smoke test.
6. Explain one failure and its fix, e.g. the failing-test branch below blocking deployment. Compare the four deployment paths, and say which ones you actually executed.
7. Name the authority boundaries: SQL admin, migration operator, `cems_runtime`, the CEMS Administrator role, and the GitHub OIDC identity.

## 9. Reproduce "CI blocks the release" (do not merge)

Run each command on its own:

```powershell
git switch -c demo/ci-blocks-release main
```

```powershell
(Get-Content tests\CampusEvents.Tests\RegistrationServiceTests.cs) -replace 'Assert.Equal\(RegistrationAttemptStatus.Unavailable, result\);', 'Assert.Equal(RegistrationAttemptStatus.Success, result); // deliberate failure' | Set-Content tests\CampusEvents.Tests\RegistrationServiceTests.cs
```

```powershell
git commit -am "DEMO ONLY: deliberately failing assertion (do not merge)"
```

```powershell
git push -u origin demo/ci-blocks-release
```

Then:

1. Open a pull request to `main`. **CEMS CI** fails at the test step, no `cems-release-*` artifact is uploaded, and with the required check enabled the PR cannot merge. Screenshot it.
2. Close the PR **without merging**, then delete the branch:

   ```powershell
   git push origin --delete demo/ci-blocks-release
   ```

## 10. Delete the resource group — only after grading

1. Wait until grading is finished **and** you have confirmed that nothing else must be retained. Deleting the resource group **permanently destroys the database**.
2. Portal → **Resource groups → `rg-cems-<alias>` → Delete resource group**. Type the name to confirm.
3. Check **Cost Management** for any remaining resources. Remove the Deployment Center user-assigned identity and federated credential if they live elsewhere. Delete the `AZURE_*` GitHub secrets and the variable.
