# CEMS — Demo and code-walkthrough outline

This is an **outline**, not a script. The capstone forbids reading a script on camera, but consulting an outline is allowed. Explain each point in your own words while the matching code is on screen. Line numbers refer to commit `main` at the time of writing; re-check them with Ctrl+G if the code moves.

## Preparation (before recording)

- [ ] **Deploy.** The app is deployed (`docs/Human-Deployment-Checklist.md` §1–7), and `README.md` shows the live URL. Every use case must run on the **deployed URL**, not `localhost`.
- [ ] **Seed the demo data.** The capstone allows this. Create it through the live UI:

  | Account | Role | Notes |
  | --- | --- | --- |
  | Administrator | Administrator | From the bootstrap script |
  | Organizer A | Organizer | Granted by the Administrator |
  | Organizer B | Organizer | Organizer-only |
  | Dual-role | Organizer + Administrator | Optional |
  | Participant | — | Ordinary registered account |

  Events to create:
  - Organizer A: **at least 11** Published future Events, so the Admin list shows a second page at page size 10. Include one Event with **capacity 1** for the last-seat bonus.
  - Organizer A: one Draft.
  - Organizer B: one Draft and one Cancelled Event (for walkthrough scenario 3).
- [ ] **Tabs and windows.** Use separate browser profiles or InPrivate windows for each signed-in role. For the duplicate scenario, open the same Event's Details page in **two tabs** of the Participant session *before* registering.
- [ ] **Captions.** Turn on YouTube captions and review them for both videos.

## Demo video (5–7 min)

| Segment | What to show |
| --- | --- |
| Scaffolding | `git clone …`, `dotnet restore`, `dotnet build`, `dotnet test`. Show the final "Passed!" line; time-lapse the wait. |
| CI | GitHub → **Actions → CEMS CI → Run workflow**, or open a PR. Show the green "Run real SQL Server relational and HTTP tests" step and the uploaded TRX and ZIP artifacts. |
| CD | Push or merge to `main`. In **CEMS Azure Deploy**, show `ci` succeed, then `deploy` (artifact SHA-256 check, OIDC login, deploy, `/Events` smoke test), then the job summary with the live URL and commit. |
| UC-001 | `/Events`: search, Category filter, page size 10/25/50, First/Previous/Next/Last, then Details. |
| UC-002 | Register a new account, log in, open a protected page (`/Registrations/Mine`), log out, then show the protected page redirects to Login. |
| UC-003 | As the Participant, Details → **Register** → confirmation. "Remaining capacity" drops by 1. |
| UC-004 | **My Registrations** → Cancel → confirmation. Details shows the capacity released. |
| UC-005 | As Organizer A, **Manage Events**: create a Draft, Publish, Edit, Cancel a Published Event, Delete an eligible Draft (through the confirmation page). |
| UC-006 | Manage → **View Registrations**: participant list, current count, remaining capacity. |
| UC-007 | As Administrator: **Users**, grant then remove Organizer; **Categories**, create, edit, delete an unused one (and show the refusal for one in use). |
| UC-008 | **Administration → Events**: the cross-owner list with paging, then cancel another owner's future Published Event. The owner is unchanged and you return to the same page. |

## Code walkthrough (10–15 min, webcam picture-in-picture)

### 1. Successful registration (5–8 min)

1. **Browser.** `Views/Events/Details.cshtml:132`. A POST form, with the anti-forgery token added by the form tag helper. Open DevTools → Network to show the POST and its `__RequestVerificationToken` field.
2. **Pipeline.** `Program.cs:125–141`, in this order:
   1. HTTP logging (metadata only);
   2. exception handler;
   3. HTTPS redirection and static files;
   4. `UseRouting`;
   5. `UseRateLimiter`;
   6. `UseAuthentication` (Identity cookie → `ClaimsPrincipal`);
   7. `UseAuthorization`;
   8. the conventional route `{controller}/{action}/{id}`.
3. **Controller.** `Controllers/RegistrationsController.cs`:
   - `[Authorize]` on the class (line 11);
   - `[ValidateAntiForgeryToken]` (line 29);
   - `Register(int id)` (line 30) resolves the signed-in user through `UserManager`. The user ID always comes from the cookie, never from the form.
4. **Business logic.** `Services/RegistrationService.cs`:
   1. Begin a transaction (line 30).
   2. Lock the Event row (line 32): `EventWriteLock.LoadAsync`, which issues `SELECT … WITH (UPDLOCK, HOLDLOCK)` (`Services/EventWriteLock.cs`).
   3. Check status and time: Published and start > now, using the injected `TimeProvider`.
   4. Check for a duplicate (line 54).
   5. Recount current registrations (line 57) and compare with capacity (line 63).
   6. Insert and commit (line 76).
5. **Response.** `RegistrationsController.cs:65`: TempData "Registration confirmed." and a redirect to Details (Post/Redirect/Get). Details recomputes the count, and "Remaining capacity" is one lower.
6. **Database evidence.** In SSMS or the Azure Query editor:

   ```sql
   SELECT * FROM Registrations WHERE EventId = <id>;
   ```

### 2. Duplicate registration rejection (3–4 min)

1. Submit **Register** from the second, stale tab.
2. **Application check.** `RegistrationService.cs:54` finds the existing (UserId, EventId) row while holding the Event lock, and returns `Duplicate`. The controller shows "You are already registered for this Event."
3. **Defense in depth.** `Data/ApplicationDbContext.cs:70` defines a unique index on (UserId, EventId), created in migration `AddParticipantRegistrations`. If two requests ever slipped past the application check, SQL Server rejects the second insert with error 2601/2627. That is caught at `RegistrationService.cs:80–92` and turned into the same `Duplicate` result, with no 500.
4. **Evidence.** The count on Details is unchanged, and `SELECT COUNT(*) FROM Registrations WHERE EventId = <id> AND UserId = '<id>'` returns 1. Test: `SameUser_CannotRegisterTwice`.

### 3. Foreign-Organizer non-published Event request (2–3 min)

1. Sign in as **Organizer A** (Organizer-only). Open Manage, then Edit on your own Event, and change the ID in the URL to **Organizer B's Draft**: `/Events/Edit/<B's id>`.
2. **Role enforcement.** `[Authorize(Roles = RoleNames.Organizer)]` on `EventsController.Edit` (line 230). A Participant would get Access Denied before any lookup.
3. **Resource lookup with owner predicate.** `EventsController.cs:236–238`: `FirstOrDefaultAsync(item => item.Id == id && item.OrganizerId == organizer.Id)`. The owner is part of the **query**, so a foreign Event is never loaded into memory.
4. **Refusal.** `EventNotFound()` (`EventsController.cs:36–40`) returns HTTP **404** with a neutral page. Show the Network tab status and that the page shows no title, description or location. Public `/Events/Details/<B's draft>` is also 404, because Drafts are never public.
5. **Why 404 and not 403.** A 403 would confirm that the Event exists and belongs to someone else, which leaks information that helps enumeration. A 404 treats "not yours" exactly like "does not exist", so an attacker learns nothing by trying IDs. This is the SRS rule for foreign resources.
6. **Test evidence:** `ForeignOrganizer_NonPublishedEventRequests_Return404WithoutDisclosingDetails`, `Edit_ForeignOrIneligibleEvent_DoesNotMutate`.

## Bonus (+10)

### Concurrent last seat

**Setup.** Use the capacity-1 Event and two Participants, each in their own browser profile. Open Details in both, then click Register in both at nearly the same moment.

**What to explain:**

- **The trace.** Both requests reach `RegistrationService`. The first takes the `UPDLOCK, HOLDLOCK` Event-row lock. The second **waits** on that lock in SQL Server.
- **The outcome.** After the first commits, the second recounts, finds 1/1, and returns `Full`: "No places are currently available."
- **Why it's safe.** The lock makes the decision serial, so there is no lost update and the count never exceeds capacity.
- **The "concurrency exception" the rubric mentions.** The database-level guard is the unique index plus the 2601/2627 catch for duplicates. Capacity is protected by the lock rather than by an exception.
- **Evidence.** `CompetingRequests_ForLastSeat_OnlyOnePersists`, and `LockedWriters_WaitForEventRowLock_AndDecideFromCommittedState`, which observes the blocked request in `sys.dm_exec_requests`.

### Safe unexpected-error response

**Trigger a fault.** Use **local** non-Development only (Lesson 9 procedure). Never put a fault in the graded live app.

```cmd
set ASPNETCORE_ENVIRONMENT=Production
```

Temporarily add `throw new InvalidOperationException("demo fault");` at the start of `HomeController.Index`, then run with `--no-launch-profile` and a local connection string.

**What to explain:**

- **The trace.** `UseExceptionHandler("/Home/Error")` (`Program.cs:129`) re-executes `HomeController.Error`, which sets 500 with `no-store` and renders `Views/Shared/Error.cshtml`. The page shows a neutral message and a Reference ID only.
- **Logs are safe.** HTTP logging records method, path, status and duration only. Security events carry IDs and outcomes. There are no passwords, cookies, tokens, query strings or connection strings.
- **Evidence.** `UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDiagnostics` and `HttpLogging_RecordsMetadataFor200_429_500_WithoutSensitiveValues`.
- **Clean up.** Remove the throw afterwards and run `git diff` to show the source is clean.
