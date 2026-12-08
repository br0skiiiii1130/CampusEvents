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
