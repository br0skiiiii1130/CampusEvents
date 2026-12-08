# CEMS — SRS Requirements Traceability Matrix (RTM)

**Source of requirements:** `docs/lessons/Lesson 00 - Project 1 - Campus Events Management System SRS v1.4.0.md`.

**Coverage:** every SRS requirement ID has one row: 8 UC, 44 FR, 22 BR, 19 NFR and 13 AC, for 106 in total. The dated, lesson-by-lesson evidence history is kept in [`docs/Project1-Traceability.md`](docs/Project1-Traceability.md). Operational controls are in [`docs/Production-Readiness.md`](docs/Production-Readiness.md).

## Status legend

| Status | Meaning |
| --- | --- |
| VERIFIED FOR LESSON SLICE | The behavior was observed successfully, by an automated test or a recorded check |
| PARTIAL | Only part of the required scope has observed evidence; for example, the local check passed but the live or manual check is pending |
| IMPLEMENTED—UNVERIFIED | The implementation exists; the observing check is outstanding |
| PENDING | Depends on the live deployment, which has not been demonstrated yet |

## Evidence context

| Item | Value |
| --- | --- |
| Date | 2026-12-08 |
| Local environment | Windows 11; .NET SDK 10.0.404; `net10.0`; EF Core and Identity 10.0.15 |
| Database (tests) | SQL Server (LocalDB by default; SQL Server 2025 locally via `CEMS_TEST_SQLSERVER`). Each test uses its own GUID-named database built from the real migrations, then dropped. |
| Local test result | 131 discovered / 131 passed / 0 failed / 0 skipped (`dotnet test`, 7 m 6 s, 0 build warnings, 2026-12-08) |
| CI (GitHub Actions) | [CEMS Azure Deploy run 47999053376](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/47999053376): `ci / build-test-publish` succeeded on `windows-2025` (LocalDB tests, Release ZIP + SHA-256). `deploy` was skipped because Azure is not configured yet. |
| Live deployment | <https://nicos-cems-eag7a2b2e0h9guht.westus-01.azurewebsites.net>, deployed 2026-12-08 by [run 48041966826](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/48041966826): CI tests passed, then the ZIP SHA-256 was verified (`F25215AA91053573D8B4F5D6C21DC8A91DB73F6DA91B760F88C9E454B813E087`), then OIDC sign-in, deploy, and the `/Events` smoke test passed. Manual probe: `/`, `/Events`, `/Account/Login` and `/Account/Register` return 200; `/Admin` returns 302 to login; HTTP redirects to HTTPS with HSTS. The live UC-001–UC-008 walk-through is pending. |

## Matrix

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
| FR-ADM-001 | Administrative Access | `[Authorize(Roles = Administrator)]` admin controllers; console-only first-Administrator bootstrap | `AdminRoutes_RequireAdministrator` (4); `AdministratorBootstrapTests` (7) | VERIFIED FOR LESSON SLICE |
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
| BR-AUT-002 | In UC-005 Organizer event-management operations (create, edit, publish, cancel, and draft  | Owner predicate on every Organizer query/command (404 for foreign) | `Lifecycle_ForeignOwnerCannotMutate`, `Edit_ForeignOrIneligibleEvent_DoesNotMutate`, `ForeignOrganizer_NonPublishedEventRequests_Return404WithoutDisclosingDetails` (2) | VERIFIED FOR LESSON SLICE |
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
| AC-010 | Automated tests cover a representative set of critical business behaviors, including at le | `tests/CampusEvents.Tests` | 131 discovered / 131 passed / 0 failed / 0 skipped (`dotnet test`, 7 m 6 s, 0 build warnings, 2026-12-08) | VERIFIED FOR LESSON SLICE |
| AC-011 | The application satisfies the required security, usability, accessibility, reliability, an | Combined NFRs | Automated parts observed; manual a11y/compat/perf pending | PARTIAL |
| AC-012 | The application is deployed to an instructor-approved environment and its required end-to- | `cems-ci.yml`, `cems-deploy-azure.yml`, `main.bicep` | CI run 47999053376 succeeded (build, LocalDB tests, ZIP + SHA-256); Deployed and smoke-tested on 2026-12-08 ([run 48041966826](https://github.com/br0skiiiii1130/CampusEvents/actions/runs/48041966826)); first Administrator bootstrapped and Organizer granted; live UC-001–UC-008 walk-through pending | PARTIAL |
| AC-013 | The repository includes concise setup documentation describing prerequisites, configuratio | `README.md` | Rewritten with actual versions and commands; reader walk-through pending | IMPLEMENTED—UNVERIFIED |

## Pending items (owner: student operator)

- **AC-012, AC-008 and the live UC-001–UC-008 checks.** Deployment §1–7 is done (see Evidence context). The first Administrator was bootstrapped through the console-only mode and an Organizer was granted on 2026-12-08. Remaining: run §8 (the live UC-001–UC-008 walk-through) on the deployed URL, then update the rows above.
- **NFR-ACC-002, NFR-COM-001, NFR-COM-002, NFR-PER-001.** Keyboard walk-through, two current browsers and two viewport widths, and the 500-Event / 2,000-Registration timing.
- **Time-zone policy.** BLOCKED—POLICY UNDECIDED until a zone is approved (`docs/Production-Readiness.md` §6).
