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
