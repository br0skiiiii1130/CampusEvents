# CEMS Project 1 — Requirements Traceability

Source of requirements: `docs/lessons/Lesson 00 - Project 1 - Campus Events Management System SRS v1.4.0.md`.

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | 2026-12-08: `dotnet build` 0 errors; `dotnet test` 1/1 passed | **PARTIAL** | EF Core, Identity, deployment still to come |
| SRS §9.2 | `GET /Events` → `EventsController.Index` → Razor → HTML | 2026-12-08: `GET /Events` → 200 `text/html; charset=utf-8`; `/Events/NoSuchAction` → 404 | **VERIFIED** | Lesson 1 slice |

## Lesson 2 — Relational data and public catalog (observed 2026-12-08, Windows 11, SQL Server 2025 default instance via `CEMS_TEST_SQLSERVER`)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 | `EventsController.Index`, `Details`; Events views | `/Events` lists Library Research Night then Career Networking Lunch | PARTIAL | Search/filter/pagination in Lesson 3 |
| FR-SRH-001 / BR-EVT-005 | `EventsController.Index` | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` passed | VERIFIED | |
| FR-SRH-002 | `EventsController.Index` ordering | same test (tie on Id) passed | VERIFIED | |
| FR-SRH-003 | `EventsController.Details` | `Details_DraftOrMissing_ReturnsEventNotFoundWith404`, `Details_Published_ReturnsEventWithCategoryAndOrganizer` passed; HTTP 404 for 999999 and Draft id | VERIFIED | |
| FR-SRH-004 | `Views/Events/Details.cshtml` | Displayed fields | PARTIAL | Availability needs registrations (Lesson 7) |
| BR-EVT-001 / 003 / 004 | `InitialCemsCatalog` check constraints and FKs | `SaveChanges_ZeroCapacity_IsRejectedBySqlServer` passed | VERIFIED | |
| BR-CAT-002 | Restrict FK Event→Category | Migration inspection | IMPLEMENTED—UNVERIFIED | |
| Dev seed | `DbInitializer` (Development only) | `SeedAsync_IsIdempotentWithEmptyAndPartialDevelopmentData` 3/3 passed | VERIFIED | |

## Lesson 3 — Search, filtering, pagination (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| FR-SRH-005 | `EventsController.Index` Title/Location `Contains` | `Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents` passed | VERIFIED | |
| FR-SRH-006 | Category predicate | same test passed | VERIFIED | |
| FR-SRH-007 | `Views/Events/Index.cshtml` empty state | `Index_NoPublicMatches_NormalizesPageAndReturnsEmptyState` passed | VERIFIED | |
| FR-SRH-009 | `EventSearchViewModel`, First/Previous/Next/Last links, 10/25/50 sizes, `BadRequest` view | Pagination (3), normalization (4), invalid-size (3), HTTP (3) cases passed; `/Events?pageSize=7` → 400 | VERIFIED | |
| NFR-PER-002 | `CountAsync` + `Skip/Take` before materialization | Code review of composed query | IMPLEMENTED—UNVERIFIED | Inspect SQL log for `OFFSET … FETCH` |
| Test run | 22 discovered / 22 passed / 0 failed / 0 skipped | `dotnet test` | — | |

## Lesson 4 — Identity, authentication, roles (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-002 / FR-ACC-001 | `AccountController.Register`, `RegisterViewModel` | `DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount` passed | VERIFIED | |
| FR-ACC-002 | Identity `RequireUniqueEmail` | same test | VERIFIED | |
| FR-ACC-003 | `AccountController.Login` | `AuthenticatedParticipant_WithIdentityCookie_CanAccessParticipantPage` passed | VERIFIED | |
| FR-ACC-004 | Generic `Invalid login attempt.` | `UnknownEmail_AndWrongPassword_ShowSameGenericLoginError` passed | VERIFIED | |
| FR-ACC-005 / NFR-SEC-003 | `[Authorize]` POST Logout with antiforgery | `Logout_RejectsMissingToken_ThenEndsSignedInSession` passed | VERIFIED | |
| FR-ACC-006 | `[Authorize]` on `ParticipantController` | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl` passed | PARTIAL | Registration/organizer/admin operations come later |
| FR-ACC-007 | `Url.IsLocalUrl` return handling | `ExternalReturnUrl_FallsBackToLocalEventsPage` passed | VERIFIED | |
| BR-AUT-001 / BR-AUT-004 | Role-protected endpoints | `AuthenticatedParticipant_RoleProtectedProbe_IsDenied`, `OrganizerRole_AllowsTestOnlyProtectedEndpoint` passed | PARTIAL | |
| NFR-SEC-002 | ASP.NET Core Identity password hashing | Code review | VERIFIED | |
| NFR-SEC-004 | Seed credentials in User Secrets only | `git grep` shows no passwords | VERIFIED | |
| Migration safety | `AddIdentityAuthentication` | Events `Id/OrganizerId` identical before/after update; `seed-organizer-001` retained with Organizer role | VERIFIED | |
| Test run | 30 / 30 passed | `dotnet test` | — | |

## Lesson 5 — Organizer forms, validation, ownership (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005 / FR-EVT-001 / FR-EVT-002 | `EventsController.Create` (server sets OrganizerId, Draft, CreatedAt) | R2 valid create passed | VERIFIED | |
| FR-EVT-003 / FR-EVT-004 / BR-EVT-001 / 003 / 004 | `EventInputModel`, `ValidateCategoryAsync` | R3 invalid create (5 cases) passed | VERIFIED | |
| FR-EVT-005 | `EventsController.Manage` | R1 passed | VERIFIED | |
| FR-EVT-006 / BR-AUT-002 | Owner + Draft lookup on Edit GET/POST | R4 (3 cases), R5 passed | PARTIAL | Published edit added in Lesson 6 |
| NFR-USA-002 / NFR-ACC-001 | Labeled form controls, ModelState redisplay | R3/R5 redisplay assertions | IMPLEMENTED—UNVERIFIED | Browser check pending |
| Test run | 41 / 41 passed | `dotnet test` | — | Two Lesson 3 controller tests omitted by the Lesson 5 listing were restored |

## Lesson 6 — Event lifecycle (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| FR-EVT-007 / BR-EVT-002 | `EventsController.Publish` | `Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery`, `Publish_RejectedStatesOrTimes_NeverWrite` (4) passed | VERIFIED | |
| FR-EVT-008 | Published upcoming Event appears in `/Events` | same publish test | VERIFIED | |
| FR-EVT-009 / BR-EVT-006 | `EventsController.Cancel` | `Cancel_RefusesIneligibleStateOrStart` (4) passed | VERIFIED | |
| FR-EVT-010 / FR-SRH-008 / BR-EVT-007 / BR-EVT-010 | Cancelled retained; Details shows Cancelled; Edit refused | publish test (Details visible), `Edit_CancelledIsRefused` passed | VERIFIED | |
| FR-EVT-011 / BR-EVT-008 | `Delete` GET confirmation + `DeleteConfirmed` POST | `Delete_ConfirmationGetIsSafe_AndPostDeletesDraft`, `Delete_RefusesPublishedCancelledAndForeign` (3) passed | PARTIAL | Registration check added in Lesson 7 |
| FR-EVT-006 (Published edit) | Edit accepts owned Draft/Published | `Edit_Published_ValidAndInvalidChanges` passed | VERIFIED | |
| BR-AUT-002 / BR-AUT-004 / NFR-SEC-001 / NFR-SEC-003 | Role + owner checks, antiforgery on every POST | `LifecyclePosts_RequireRoleAndAntiforgery` (4), `Lifecycle_ForeignOwnerCannotMutate` (2) passed | VERIFIED | |
| NFR-USA-003 / NFR-USA-004 | Confirmation page; TempData feedback | Delete test; Manage feedback | IMPLEMENTED—UNVERIFIED | Browser check pending |
| Test run | 61 / 61 passed | `dotnet test` | — | |

## Lesson 7 — Registration, capacity, reliability (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-003 / FR-REG-001 / FR-REG-002 | `RegistrationsController.Register`, `RegistrationService` | `Register_ValidPost_PersistsAndConfirms` passed | VERIFIED | |
| FR-REG-003 / BR-REG-002 | Unique index (UserId, EventId) + service Duplicate outcome | `SameUser_CannotRegisterTwice` passed | VERIFIED | |
| FR-REG-004 / BR-REG-003 / NFR-REL-003 | `UPDLOCK, HOLDLOCK` Event-row lock in transaction | `CompetingRequests_ForLastSeat_OnlyOnePersists`, `RegisterAndCapacityEdit_*` passed | VERIFIED | Concurrency on SQL Server 2025 default instance |
| FR-REG-005 / BR-REG-004 | Service eligibility (Published, not started) | `DraftEvent_IsUnavailable`, `Register_DraftPost_ExplainsUnavailability` passed | VERIFIED | |
| UC-004 / FR-REG-006 | `RegistrationsController.Mine` | HTTP tests | VERIFIED | |
| FR-REG-007 / FR-REG-008 / BR-REG-005 / BR-REG-006 | `RegistrationsController.Cancel` (own row, before start) | `OwnCancellation_DoesNotDeleteAnotherUsersRegistration` passed | VERIFIED | |
| FR-SRH-004 | `EventDetailsViewModel` count + remaining capacity | `Register_ValidPost_PersistsAndConfirms`, Details view-model test passed | VERIFIED | |
| BR-EVT-009 | Locked Edit POST capacity floor | `PublishedCapacity_BelowCurrentCount_IsRejected` passed | VERIFIED | |
| BR-EVT-008 | Locked DeleteConfirmed refuses Drafts with registrations | `DraftDelete_WithRegistration_IsRefused` passed | VERIFIED | |
| BR-REG-001 / FR-ACC-006 | `[Authorize]` RegistrationsController + antiforgery | `Register_RequiresAuthenticationAndAntiforgery` passed | VERIFIED | |
| Test run | 74 / 74 passed | `dotnet test` | — | |

## Lesson 8 — Organizer oversight and Administrator workflows (observed 2026-12-08)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-006 / FR-REG-009 / FR-REG-010 | `EventsController.Registrations` (Organizer AND (owner OR Administrator)) | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced`, `RegistrationLinks_ReflectIndependentRolesAndOwnerScope` passed | VERIFIED | |
| UC-007 / FR-ADM-001 / BR-AUT-003 | Class-level `[Authorize(Roles = Administrator)]` on Admin controllers | `AdminRoutes_RequireAdministrator` (4) passed | VERIFIED | |
| FR-ADM-002 | `AdminUsersController` grant/remove Organizer only | `OrganizerRole_GrantAndRemoveChangeMembershipOnly` passed | VERIFIED | |
| UC-008 / FR-ADM-003 (CR-005) | `AdminController.Events`, `AdminEventsViewModel`, 10/25/50 bounded pages, 400 on invalid size | `AdminEvents_EmptyAndFirstPageBoundaries_AreExplicit` (0/1/10/11), `AdminEvents_PaginatesAcrossAllOwnersAndStatuses_WithStablePageState` (57 Events) passed | VERIFIED | |
| FR-ADM-004 | `AdminController.CancelEvent` retains OrganizerId and page state | `AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId`, `AdminCancel_RejectsInvalidStateAndTime` (4), `AdminCancel_MissingAntiforgeryTokenIsRejected` passed | VERIFIED | |
| FR-ADM-005 / FR-ADM-006 / BR-CAT-001 | `AdminCategoriesController`, CI collation + unique index (`EnforceCategoryNameUniqueness`) | `Categories_CaseVariantNamesConflict`, `CategoryDatabase_UniqueIndexRejectsCaseVariants` passed | VERIFIED | Preflight duplicate queries returned 0 rows |
| FR-ADM-007 / BR-CAT-002 | Delete guard + FK 547 handling | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` passed | VERIFIED | |
| NFR-USA-001 | Role-aware navigation | Rendered-link test | VERIFIED | |
| Test run | 95 / 95 passed | `dotnet test` | — | |

## Lesson 9 — Hardening, regression testing, release engineering (observed 2026-12-08)

### Requirement status legend

- PLANNED: requirement-related implementation is scheduled.
- DEFERRED: requirement-related work has an explicit approved deferral.
- PARTIAL: only part of the required scope is complete or supported by observed results.
- IMPLEMENTED—UNVERIFIED: implementation exists; the relevant observed check is outstanding.
- VERIFIED FOR LESSON SLICE: a bounded behavior has been observed successfully.
- FAILED: an executed check did not meet its expected result.

Lesson 1–8 records above keep their original dates and provenance. The rows below are this lesson's reconciliation of the whole project against the SRS.

### Evidence context

- **Date:** 2026-12-08.
- **Environment:** Windows 11; .NET SDK 10.0.404; net10.0.
- **Database:** SQL Server 2025 default instance. Every test gets a GUID-named database via `CEMS_TEST_SQLSERVER`, migrated from the real migrations and then dropped.
- **Clock:** `FakeTimeProvider` fixed at 2026-04-15 16:00Z, with a UTC−04 local zone.
- **Procedure:** `dotnet build` (0 warnings, 0 errors), then `dotnet test`.
- **Observed:** 122 discovered / 122 executed / 122 passed / 0 failed / 0 skipped (`dotnet test`, 6 m 48 s, 2026-12-08). An earlier full run on the same code, during a period when the local SQL Server instance was stalling (a `sys.databases` query took about 3 min), reported 4 failures in Publish/Cancel refusal cases, each taking 35–90 s. Those 8 cases then passed alone, the Hardening and Organizer classes passed together (78/78), and the full rerun passed. The failure is recorded as environmental and not reproduced.
- **Commit:** branch `lesson-09` (the commit message "Lesson 09: Implemented and Verified").
- **Manual browser checks:** NOT EXECUTED by the agent, unless stated otherwise.

### SRS traceability matrix (one row per SRS ID: 8 UC, 44 FR, 22 BR, 19 NFR, 13 AC = 106)

| ID | Requirement (SRS title) | Implementation / Artifact | Verification / Evidence | Status |
| --- | --- | --- | --- | --- |
| UC-001 | Browse, Search, and View Events | `EventsController`.Index/Details, `EventSearchViewModel`, Events views | Catalog tests (ordering, search, Category, paging, normalization, HTTP); live browse pending | PARTIAL |
| UC-002 | Create an Account and Authenticate | `AccountController`, ASP.NET Core Identity, cookie config | `AuthenticationHttpTests` (8), lockout and rate-limit tests; live pending | PARTIAL |
| UC-003 | Register for an Event | `RegistrationService`, `RegistrationsController`.Register, Details view | `RegistrationServiceTests`, `Register_ValidPost_PersistsAndConfirms`, Register interleavings; live pending | PARTIAL |
| UC-004 | Review and Cancel Own Registrations | `RegistrationsController`.Mine/Cancel (Event-row lock) | `OwnCancellation_DoesNotDeleteAnotherUsersRegistration`, Registration Cancel interleavings; live pending | PARTIAL |
| UC-005 | Create and Manage an Owned Event | `EventsController` Manage/Create/Edit/Publish/Cancel/Delete | Lesson 5–6 Organizer HTTP tests; Publish/Cancel interleavings; live pending | PARTIAL |
| UC-006 | Review Registrations for an Owned Event | `EventsController`.Registrations | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced`, `RegistrationLinks_ReflectIndependentRolesAndOwnerScope`; live pending | PARTIAL |
| UC-007 | Manage Categories and Organizer Access | `AdminUsersController`, `AdminCategoriesController` | `OrganizerRole_GrantAndRemoveChangeMembershipOnly`, Category tests; live pending | PARTIAL |
| UC-008 | Perform Administrative Event Oversight | `AdminController`.Events/CancelEvent | Admin paging (0/1/10/11, 57 rows), cancel, antiforgery tests; live pending | PARTIAL |
| FR-ACC-001 | Account Registration | `AccountController.Register`, `RegisterViewModel` | `DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount`; rate-limit recovery create | VERIFIED FOR LESSON SLICE |
| FR-ACC-002 | Unique Account Identity | Identity `RequireUniqueEmail` | `DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount` | VERIFIED FOR LESSON SLICE |
| FR-ACC-003 | Login | `AccountController.Login` | `AuthenticatedParticipant_WithIdentityCookie_CanAccessParticipantPage` | VERIFIED FOR LESSON SLICE |
| FR-ACC-004 | Invalid Login | Generic login error | `UnknownEmail_AndWrongPassword_ShowSameGenericLoginError`; lockout test (same message) | VERIFIED FOR LESSON SLICE |
| FR-ACC-005 | Logout | `AccountController.Logout` (POST + antiforgery) | `Logout_RejectsMissingToken_ThenEndsSignedInSession` | VERIFIED FOR LESSON SLICE |
| FR-ACC-006 | Protected Operations | `[Authorize]` / role attributes | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl`, `AuthenticatedParticipant_RoleProtectedProbe_IsDenied` | VERIFIED FOR LESSON SLICE |
| FR-ACC-007 | Login Return Flow | `LocalRedirect` on `ReturnUrl` | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl`, `ExternalReturnUrl_FallsBackToLocalEventsPage` | VERIFIED FOR LESSON SLICE |
| FR-ADM-001 | Administrative Access | `[Authorize(Roles = Administrator)]` admin controllers | `AdminRoutes_RequireAdministrator` (4) | VERIFIED FOR LESSON SLICE |
| FR-ADM-002 | Manage Organizer Access | `AdminUsersController` Grant/RemoveOrganizer (logged) | `OrganizerRole_GrantAndRemoveChangeMembershipOnly`, `SecurityEvents_…` | VERIFIED FOR LESSON SLICE |
| FR-ADM-003 | View Event Oversight List | `AdminController.Events`, `AdminEventsViewModel` | `AdminEvents_EmptyAndFirstPageBoundaries_AreExplicit` (4), `AdminEvents_PaginatesAcrossAllOwnersAndStatuses_WithStablePageState` | VERIFIED FOR LESSON SLICE |
| FR-ADM-004 | Cancel Any Eligible Event | `AdminController.CancelEvent` (Event-row lock) | `AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId`, `AdminCancel_RejectsInvalidStateAndTime`, Admin Cancel interleavings | VERIFIED FOR LESSON SLICE |
| FR-ADM-005 | Create Category | `AdminCategoriesController.Create` | `Categories_CaseVariantNamesConflict` | VERIFIED FOR LESSON SLICE |
| FR-ADM-006 | Edit Category | `AdminCategoriesController.Edit` | `Categories_CaseVariantNamesConflict` | VERIFIED FOR LESSON SLICE |
| FR-ADM-007 | Delete Unused Category | `AdminCategoriesController.DeleteConfirmed` | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` | VERIFIED FOR LESSON SLICE |
| FR-EVT-001 | Create Event | `EventsController`.Create | `Create_ValidPost_ForcesAuthenticatedOwnerAndDraft` | VERIFIED FOR LESSON SLICE |
| FR-EVT-002 | Draft Creation | Server-assigned Draft status | `Create_ValidPost_ForcesAuthenticatedOwnerAndDraft` | VERIFIED FOR LESSON SLICE |
| FR-EVT-003 | Event Information | `EventInputModel`, Create/Edit views | `Create_ValidPost_ForcesAuthenticatedOwnerAndDraft` | VERIFIED FOR LESSON SLICE |
| FR-EVT-004 | Event Validation | Data annotations + date/capacity checks | `Create_InvalidInput_RedisplaysFormWithoutWrite`, `Edit_OwnedDraft_ValidAndInvalidPosts_PreserveBoundaries` | VERIFIED FOR LESSON SLICE |
| FR-EVT-005 | Organizer Event List | `EventsController`.Manage | `Manage_RealRoleAndOwnerScoping_IsEnforced` | VERIFIED FOR LESSON SLICE |
| FR-EVT-006 | Edit Owned Event | `EventsController`.Edit (locked) | `Edit_OwnedDraft_…`, `Edit_Published_ValidAndInvalidChanges`, `Edit_ForeignOrIneligibleEvent_DoesNotMutate` | VERIFIED FOR LESSON SLICE |
| FR-EVT-007 | Publish Event | `EventsController`.Publish (locked) | `Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery`, `Publish_RejectedStatesOrTimes_NeverWrite`, Publish interleavings | VERIFIED FOR LESSON SLICE |
| FR-EVT-008 | Public Availability After Publication | Public catalog filter on Published | `Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery` | VERIFIED FOR LESSON SLICE |
| FR-EVT-009 | Cancel Owned Event | `EventsController`.Cancel (locked) | `Cancel_RefusesIneligibleStateOrStart`, Organizer Cancel interleavings | VERIFIED FOR LESSON SLICE |
| FR-EVT-010 | Cancelled Event State | Cancelled state rules | `Edit_CancelledIsRefused`, `CancelledEvent_IsUnavailable` | VERIFIED FOR LESSON SLICE |
| FR-EVT-011 | Delete Draft Event | `EventsController`.Delete/DeleteConfirmed (locked) | `Delete_ConfirmationGetIsSafe_AndPostDeletesDraft`, `Delete_RefusesPublishedCancelledAndForeign`, `DraftDelete_WithRegistration_IsRefused` | VERIFIED FOR LESSON SLICE |
| FR-REG-001 | Register for Event | `RegistrationService`.TryRegisterAsync | `Register_ValidPost_PersistsAndConfirms` | VERIFIED FOR LESSON SLICE |
| FR-REG-002 | Registration Confirmation | TempData confirmation | `Register_ValidPost_PersistsAndConfirms` | VERIFIED FOR LESSON SLICE |
| FR-REG-003 | Prevent Duplicate Registration | Duplicate check + unique (UserId, EventId) index | `SameUser_CannotRegisterTwice` | VERIFIED FOR LESSON SLICE |
| FR-REG-004 | Enforce Event Capacity | Event-row lock + recount | `CompetingRequests_ForLastSeat_OnlyOnePersists` | VERIFIED FOR LESSON SLICE |
| FR-REG-005 | Registration Eligibility | Published/future check after lock | `DraftEvent_IsUnavailable`, `CancelledEvent_IsUnavailable`, `Register_DraftPost_ExplainsUnavailability`, `RegistrationEligibility_UsesConfiguredZone_OnBothSidesOfExactStart` | VERIFIED FOR LESSON SLICE |
| FR-REG-006 | View My Registrations | `RegistrationsController`.Mine | Lesson 7 HTTP tests | VERIFIED FOR LESSON SLICE |
| FR-REG-007 | Cancel Own Registration | `RegistrationsController`.Cancel (locked) | `OwnCancellation_DoesNotDeleteAnotherUsersRegistration`, Registration Cancel interleavings | VERIFIED FOR LESSON SLICE |
| FR-REG-008 | Release Capacity | Delete row releases seat | `OwnCancellation_…`; Details availability test | VERIFIED FOR LESSON SLICE |
| FR-REG-009 | Organizer Registration List | `EventsController`.Registrations | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced` | VERIFIED FOR LESSON SLICE |
| FR-REG-010 | Registration Count | `OrganizerRegistrationViewModel` count/remaining | `OrganizerOversight_…` | VERIFIED FOR LESSON SLICE |
| FR-SRH-001 | Browse Upcoming Events | `EventsController`.Index | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` | VERIFIED FOR LESSON SLICE |
| FR-SRH-002 | Event Ordering | `OrderBy(Start).ThenBy(Id)` | same test; pagination tie-break test | VERIFIED FOR LESSON SLICE |
| FR-SRH-003 | Event Details | `EventsController`.Details | `Details_Published_ReturnsEventWithCategoryAndOrganizer`, `Details_DraftOrMissing_ReturnsEventNotFoundWith404` | VERIFIED FOR LESSON SLICE |
| FR-SRH-004 | Event Detail Information | `EventDetailsViewModel` (availability) | `Details_PublishedEvent_ProvidesCurrentAvailabilityModel` | VERIFIED FOR LESSON SLICE |
| FR-SRH-005 | Search Events | Title/Location `Contains` | `Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents` | VERIFIED FOR LESSON SLICE |
| FR-SRH-006 | Filter by Category | Category predicate | same test | VERIFIED FOR LESSON SLICE |
| FR-SRH-007 | No Results Feedback | Empty-state markup | `Index_NoPublicMatches_NormalizesPageAndReturnsEmptyState` | VERIFIED FOR LESSON SLICE |
| FR-SRH-008 | Cancelled Event Visibility | Details shows Cancelled by direct link | `CancelledEventDetails_RemainVisibleByDirectLink_WithoutRegistrationForm` | VERIFIED FOR LESSON SLICE |
| FR-SRH-009 | Paginated Event Browsing | 10/25/50 paging, `BadRequest` view | Pagination (3), normalization (4), malformed HTTP (3), invalid size tests | VERIFIED FOR LESSON SLICE |
| BR-AUT-001 | Registration management, organizer functions, and administrator functions require an authe | `[Authorize]` on registration/organizer/admin | Anonymous redirect and role tests | VERIFIED FOR LESSON SLICE |
| BR-AUT-002 | In UC-005 Organizer event-management operations (create, edit, publish, cancel, and draft  | Owner checks after Event lock | `Lifecycle_ForeignOwnerCannotMutate`, `Edit_ForeignOrIneligibleEvent_DoesNotMutate` | VERIFIED FOR LESSON SLICE |
| BR-AUT-003 | Administrative functions are available only to users with Administrator access. | Administrator role on admin controllers | `AdminRoutes_RequireAdministrator` | VERIFIED FOR LESSON SLICE |
| BR-AUT-004 | Authorization shall be enforced by the server even when the user interface hides or disabl | Server attributes independent of UI | Direct-URL tests (`RegistrationLinks_…`, `LifecyclePosts_RequireRoleAndAntiforgery`) | VERIFIED FOR LESSON SLICE |
| BR-CAT-001 | Category names shall be unique without regard to letter case. | CI collation + unique index `IX_Categories_Name` | `CategoryDatabase_UniqueIndexRejectsCaseVariants`, `Categories_CaseVariantNamesConflict` | VERIFIED FOR LESSON SLICE |
| BR-CAT-002 | A category referenced by one or more events shall not be deleted. | Restrict FK + guard | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` | VERIFIED FOR LESSON SLICE |
| BR-EVT-001 | An event start date and time shall occur before its end date and time. | `CK_Events_StartBeforeEnd` + validation | `Create_InvalidInput_RedisplaysFormWithoutWrite` | VERIFIED FOR LESSON SLICE |
| BR-EVT-002 | A Draft event may be published only when its start date and time are in the future. | Publish time check after lock | `Publish_RejectedStatesOrTimes_NeverWrite`, Publish interleavings | VERIFIED FOR LESSON SLICE |
| BR-EVT-003 | Event capacity shall be a whole number greater than zero. | `CK_Events_CapacityPositive` | `SaveChanges_ZeroCapacity_IsRejectedBySqlServer` | VERIFIED FOR LESSON SLICE |
| BR-EVT-004 | Every event shall reference an existing event category. | Required FK to Category | Create validation tests | VERIFIED FOR LESSON SLICE |
| BR-EVT-005 | Only Published upcoming events are normally shown in public event browsing results. | Public catalog predicate | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` | VERIFIED FOR LESSON SLICE |
| BR-EVT-006 | A Published event may be cancelled only before the event starts. | Cancel time check after lock | `Cancel_RefusesIneligibleStateOrStart`, cancel interleavings | VERIFIED FOR LESSON SLICE |
| BR-EVT-007 | A Cancelled event shall not return to Published status in the required version of the proj | No Cancelled→Published transition | `Publish_RejectedStatesOrTimes_NeverWrite` | VERIFIED FOR LESSON SLICE |
| BR-EVT-008 | A Draft event may be permanently deleted only when it has no current registrations. | DeleteConfirmed checks registrations under lock | `DraftDelete_WithRegistration_IsRefused` | VERIFIED FOR LESSON SLICE |
| BR-EVT-009 | An organizer may not change the participant capacity of a Published event to a value lower | Capacity floor under lock | `PublishedCapacity_BelowCurrentCount_IsRejected`, `RegisterAndCapacityEdit_*` | VERIFIED FOR LESSON SLICE |
| BR-EVT-010 | A Cancelled event may no longer be edited or published by its organizer in the required ve | Cancelled edit/publish refused | `Edit_CancelledIsRefused`, `Publish_RejectedStatesOrTimes_NeverWrite` | VERIFIED FOR LESSON SLICE |
| BR-REG-001 | Only authenticated participants may hold event registrations. | `[Authorize]` on Registrations | `Register_RequiresAuthenticationAndAntiforgery` | VERIFIED FOR LESSON SLICE |
| BR-REG-002 | A participant may hold at most one current registration for a particular event. | Unique index + duplicate check | `SameUser_CannotRegisterTwice` | VERIFIED FOR LESSON SLICE |
| BR-REG-003 | The number of current registrations shall not exceed the event capacity. | Event-row lock + recount | `CompetingRequests_ForLastSeat_OnlyOnePersists`, `RegisterAndCapacityEdit_*` | VERIFIED FOR LESSON SLICE |
| BR-REG-004 | Registration is permitted only for a Published event that has not started or been cancelle | Eligibility after lock | `DraftEvent_IsUnavailable`, `CancelledEvent_IsUnavailable`, Register interleavings | VERIFIED FOR LESSON SLICE |
| BR-REG-005 | A participant may cancel only the participant's own registration. | Owner-scoped Cancel | `OwnCancellation_DoesNotDeleteAnotherUsersRegistration` | VERIFIED FOR LESSON SLICE |
| BR-REG-006 | Cancelling a registration removes that participant from the event's current registration c | Row deletion | `OwnCancellation_…` | VERIFIED FOR LESSON SLICE |
| NFR-ACC-001 | Form controls shall have programmatically associated labels or equivalent accessible names | `<label asp-for>` on every form | Markup review; keyboard/screen-reader pass NOT EXECUTED | PARTIAL |
| NFR-ACC-002 | Core application workflows, including public Event pagination controls, shall be operable  | Links/buttons only; no mouse-only controls | Keyboard walk-through NOT EXECUTED | IMPLEMENTED—UNVERIFIED |
| NFR-ACC-003 | Pages shall use meaningful document headings and semantic HTML appropriate to the content, | `<h1>` per page, semantic lists/tables | Markup review | PARTIAL |
| NFR-COM-001 | The application shall support the current stable versions used in the course of at least t | Plain HTML + project CSS | Two-browser check NOT EXECUTED | IMPLEMENTED—UNVERIFIED |
| NFR-COM-002 | Core pages shall remain usable on common laptop and mobile-width browser viewports without | Responsive `site.css` | Viewport check NOT EXECUTED | IMPLEMENTED—UNVERIFIED |
| NFR-PER-001 | With a representative classroom dataset of up to 500 events and 2,000 current registration | Bounded queries | 500/2,000 timing NOT EXECUTED | PARTIAL |
| NFR-PER-002 | Public Event search, Category filtering, and pagination shall be performed by server-side  | DB-side filter/count/order/Skip/Take | Query review; paging tests | VERIFIED FOR LESSON SLICE |
| NFR-REL-001 | Successfully completed create, update, registration, and cancellation operations shall rem | EF Core + SQL Server | Fresh-context reads in tests; restart/redeploy NOT EXECUTED | PARTIAL |
| NFR-REL-002 | Validation or authorization failures shall not partially apply the requested data change. | Validation before write; transactions roll back | `…NeverWrite`, `…DoesNotMutate`, interleaving refusals leave rows unchanged | VERIFIED FOR LESSON SLICE |
| NFR-REL-003 | The saved application state shall not contain more current registrations for an event than | Event-row lock | Last-seat, capacity-edit, Register interleavings | VERIFIED FOR LESSON SLICE |
| NFR-SEC-001 | The system shall enforce authorization on the server for every protected operation. | Server role/owner checks | Direct-URL and foreign-owner tests | VERIFIED FOR LESSON SLICE |
| NFR-SEC-002 | The system shall use the approved authentication framework for password storage and creden | Identity hashing, password policy, lockout | Config review; auth tests | VERIFIED FOR LESSON SLICE |
| NFR-SEC-003 | State-changing form requests shall use the framework's normal protection against cross-sit | `[ValidateAntiForgeryToken]` on all 16 POST actions | Missing-token tests; attribute audit | VERIFIED FOR LESSON SLICE |
| NFR-SEC-004 | The application shall not expose secret keys, connection credentials, or production passwo | User secrets, `.gitignore`, App Service settings | `git ls-files` review; host review pending | PARTIAL |
| NFR-SEC-005 | User-visible unexpected-error responses shall not reveal stack traces, database connection | Exception handler + generic Error view | `UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDiagnostics` | VERIFIED FOR LESSON SLICE |
| NFR-USA-001 | Navigation shall clearly indicate the primary actions available to the current user. | Role-aware `_Layout` navigation | `RegistrationLinks_…`; browser task matrix NOT EXECUTED | PARTIAL |
| NFR-USA-002 | Forms shall display understandable validation feedback and preserve valid user-entered val | Validation summary + retained values | `Create_InvalidInput_RedisplaysFormWithoutWrite` | VERIFIED FOR LESSON SLICE |
| NFR-USA-003 | Destructive actions such as cancelling an event or deleting a Draft event shall require an | Confirmation pages / POST forms | `Delete_ConfirmationGetIsSafe_AndPostDeletesDraft` | VERIFIED FOR LESSON SLICE |
| NFR-USA-004 | Important operations such as event publication, event registration, registration cancellat | TempData status/error messages | Feedback assertions in HTTP tests | VERIFIED FOR LESSON SLICE |
| AC-001 | Visitors can browse, search, filter, navigate paginated results while retaining active sea | Catalog | See FR-SRH rows; live NOT EXECUTED | PARTIAL |
| AC-002 | Users can register, log in, log out, and are prevented from using protected capabilities w | Identity | See FR-ACC rows; live NOT EXECUTED | PARTIAL |
| AC-003 | Organizers can create, validate, edit, publish, cancel, and when eligible delete owned eve | Organizer lifecycle | See FR-EVT rows; live NOT EXECUTED | PARTIAL |
| AC-004 | Participants can register for eligible events, view their registrations, and cancel their  | Registration | See FR-REG-001–008; live NOT EXECUTED | PARTIAL |
| AC-005 | Capacity, duplicate-registration, event-status, ownership, and category rules are enforced | Server-enforced rules | See BR rows | VERIFIED FOR LESSON SLICE |
| AC-006 | Organizers can view current registrations for owned events without gaining management acce | Organizer roster | See FR-REG-009/010 | VERIFIED FOR LESSON SLICE |
| AC-007 | Administrators can manage organizer access, event categories, application-wide Event overs | Administrator workflows | See FR-ADM rows; live NOT EXECUTED | PARTIAL |
| AC-008 | Application data persists in the relational database and remains available after page refr | Persistence | Restart/redeploy persistence pending (Lesson 10) | PARTIAL |
| AC-009 | Important validation, authentication, authorization, and business-rule failures produce co | Controlled refusals + generic 500 | Negative tests; `UnexpectedFault_…` | VERIFIED FOR LESSON SLICE |
| AC-010 | Automated tests cover a representative set of critical business behaviors, including at le | `tests/CampusEvents.Tests` | 122 discovered / 122 executed / 122 passed / 0 failed / 0 skipped (`dotnet test`, 6 m 48 s, 2026-12-08). An earlier full run on the same code, during a period when the local SQL Server instance was stalling (a `sys.databases` query took about 3 min), reported 4 failures in Publish/Cancel refusal cases, each taking 35–90 s. Those 8 cases then passed alone, the Hardening and Organizer classes passed together (78/78), and the full rerun passed. The failure is recorded as environmental and not reproduced. | VERIFIED FOR LESSON SLICE |
| AC-011 | The application satisfies the required security, usability, accessibility, reliability, an | Combined NFRs | Automated parts observed; manual a11y/compat/perf pending | PARTIAL |
| AC-012 | The application is deployed to an instructor-approved environment and its required end-to- | CI Release package; Azure artifacts | Pending live deployment; stays PENDING until demonstrated | PARTIAL |
| AC-013 | The repository includes concise setup documentation describing prerequisites, configuratio | `README.md` | Rewritten with actual versions and commands; reader walk-through pending | IMPLEMENTED—UNVERIFIED |

### Lesson 9 changes and focused evidence

| Change | Artifact | Evidence | Status |
| --- | --- | --- | --- |
| Generic 500 error boundary | `HomeController.Error`, `Views/Shared/Error.cshtml` | `UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDiagnostics` | VERIFIED FOR LESSON SLICE |
| Account-form rate limit (429, accessible page, `Retry-After`) | `Program.cs` `account-post`; `[EnableRateLimiting]` on Login/Register POST | `AccountPosts_ExceedBudget_Return429_RejectedCreateWritesNoUser_AndBudgetReplenishes`; `RateLimitPolicy_AppliesToAccountFormPostsOnly` | VERIFIED FOR LESSON SLICE |
| Identity lockout | `lockoutOnFailure: true`; `Lockout` options | `RepeatedFailedLogins_LockAccount_WithGenericFeedback_UntilUnlocked` | VERIFIED FOR LESSON SLICE |
| Metadata-only HTTP logging | `AddHttpLogging` allowlist; `UseHttpLogging` before the exception handler | `HttpLogging_RecordsMetadataFor200_429_500_WithoutSensitiveValues` | VERIFIED FOR LESSON SLICE |
| One Event-lock protocol | `Services/EventWriteLock.cs`, used by Register, Edit, DeleteConfirmed, Publish, Cancel, Admin Cancel, Registration Cancel | `LockedWriters_WaitForEventRowLock_AndDecideFromCommittedState` (10 cases, blocked state observed in `sys.dm_exec_requests`) | VERIFIED FOR LESSON SLICE |
| Structured security events | `AdminUsersController`, `AdminController`, `EventsController.Registrations`, `AccountController.Login` | `SecurityEvents_RecordServerResolvedActorAndOutcome_WithoutRosterOrSecrets` | VERIFIED FOR LESSON SLICE |
| Cookie and Data Protection | `ConfigureApplicationCookie` (HttpOnly, Secure, Lax, 8 h sliding); `SetApplicationName` | Config review; host check pending | IMPLEMENTED—UNVERIFIED |
| Configurable application time zone | `Services/ApplicationTimeProvider.cs`, `Application:TimeZoneId` validated at startup | `ApplicationTimePolicyTests` (9 cases: conversion, different host zone, DST transitions, invalid zone/startup, exact-start eligibility) | VERIFIED FOR LESSON SLICE (mechanism) / **BLOCKED—POLICY UNDECIDED** (no approved zone) |
| Missing inventory test | `RegistrationServiceTests.CancelledEvent_IsUnavailable`; `HardeningHttpTests.CancelledEventDetails_RemainVisibleByDirectLink_WithoutRegistrationForm` | Listed in the Lesson 9 inventory but absent from earlier listings; added | VERIFIED FOR LESSON SLICE |
| Dependency audit | `dotnet list … package --vulnerable --include-transitive` | 2026-12-08, nuget.org: no vulnerable packages in either project | VERIFIED FOR LESSON SLICE |
| CI workflow | `.github/workflows/cems-ci.yml` (windows-2025, LocalDB, Release, TRX, publish, zip, SHA-256) | Pending the first run on GitHub; failing-test gate demonstration pending | IMPLEMENTED—UNVERIFIED |

### Operational control and release-decision record

The full register is in [`Production-Readiness.md`](Production-Readiness.md).

| Control | Owner | Status | Next action |
| --- | --- | --- | --- |
| `OPS-ACCOUNT` | Application maintainer | VERIFIED (local) | Approve production budget |
| `OPS-HTTP-LOG` | Application/host operator | VERIFIED (local) / BLOCKED—HOST NOT SPECIFIED | Choose sink and retention |
| `OPS-PRIV` | Deployment/DB/security owner | NOT VERIFIED | Create separate principals (Lesson 10) |
| `OPS-SECRETS` | Host operator | VERIFIED (repository) / NOT VERIFIED (host) | Inspect host configuration |
| `OPS-DATA` | Data/privacy owner | BLOCKED—POLICY UNDECIDED | Retention and access decision |
| `OPS-SUPPLY` | Release maintainer | VERIFIED (2026-12-08) | Record CI digest |
| `OPS-RECOVERY` | DBA/operations/security owner | NOT VERIFIED | Rehearsal or tabletop; approve RPO/RTO |

## Lesson 10 — Cloud deployment, DevOps and midterm delivery (2026-12-08)

### Evidence context

- **Date:** 2026-12-08.
- **Environment:** Windows 11; .NET SDK 10.0.404; SQL Server 2025 (tests).
- **Azure:** no resources exist. Creating them is a human step (`docs/Human-Deployment-Checklist.md`), so every live check below is **NOT EXECUTED**.
- **Deployment path selected:** hybrid. Manual artifacts are ready; the automated path is PARTIAL; the AI-assisted path is not executed.
- **Local tests:** 129 discovered / 129 passed / 0 failed / 0 skipped (`dotnet test`, 7 m 12 s, 0 build warnings)

### Requirement and acceptance records

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| AC-008 / NFR-REL-001 | Azure SQL free-offer DB (`infrastructure/main.bicep`); EF migrations applied by the operator | Live refresh, restart and redeploy persistence: NOT EXECUTED | PARTIAL | Checklist §8 |
| AC-010 | `tests/CampusEvents.Tests`; `cems-ci.yml` runs them on `windows-2025` with LocalDB | Local: 129 discovered / 129 passed / 0 failed / 0 skipped (`dotnet test`, 7 m 12 s, 0 build warnings). GitHub CI run: recorded below once observed. | VERIFIED FOR LESSON SLICE (local) | |
| AC-012 | `cems-deploy-azure.yml` (`needs: ci`, SHA-256 check, OIDC, `webapps-deploy@v3`, `/Events` smoke test); `cems-provision-azure.yml`; `main.bicep` | No Azure deployment has been demonstrated | **PENDING** | Stays pending until the live workflows are demonstrated (checklist §6–8) |
| AC-013 | `README.md` (Lesson 10 artifact table), `Human-Deployment-Checklist.md`, `Deployment-Paths.md`, `Operations-SOP.md` | Doc review | IMPLEMENTED—UNVERIFIED | Reader walk-through pending |
| UC-001–UC-008 (live) | Same code as Lesson 9 plus the Administrator bootstrap | Live checklist §8: NOT EXECUTED | PARTIAL | Local evidence in the Lesson 9 matrix |
| UC-007 / FR-ADM-001 (production bootstrap) | `Data/AdministratorBootstrap.cs`, `--bootstrap-administrator`, `scripts/Bootstrap-Administrator.ps1` | `AdministratorBootstrapTests` (7 cases): first create, second refused, existing account promoted without a password change, missing config writes nothing (3), weak password rejected, no HTTP endpoint. CLI without credentials exits with code 2, web server not started. | VERIFIED FOR LESSON SLICE | Development seeding remains `IsDevelopment()`-only |
| Migration separation | `scripts/New-MigrationArtifacts.ps1`, `scripts/Invoke-MigrationBundle.ps1`, `infrastructure/sql/create-runtime-user.sql` | 2026-12-08: idempotent script generated (4 migrations, 41 `IF NOT EXISTS` guards); self-contained win-x64 bundle built. Not applied to any Azure database. | IMPLEMENTED—UNVERIFIED (Azure) | No migration in the web app or the deploy job |
| CI blocks release | `deploy` `needs: ci`; reproduction steps in checklist §9 | Failing-branch demonstration: NOT EXECUTED (needs a GitHub PR run) | IMPLEMENTED—UNVERIFIED | Do not merge the demo branch |

### GitHub Actions observations

| Workflow | Run / commit | Observed result |
| --- | --- | --- |
| CEMS Azure Deploy (push to `main`) → `ci / build-test-publish` | [run 47999053376](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/47999053376), commit `f3c2b16` | **success** on `windows-2025`: .NET 10 SDK installed, LocalDB started, Release build, real SQL Server tests passed, TRX uploaded, publish, ZIP + SHA-256 uploaded (`cems-release-f3c2b16…`). The ZIP digest is shown in the run's job summary. |
| CEMS Azure Deploy → `deploy` | same run | **skipped**, as designed (no `AZURE_WEBAPP_NAME` yet; no Azure resources) |
