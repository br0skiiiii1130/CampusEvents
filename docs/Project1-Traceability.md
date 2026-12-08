# CEMS Project 1 — Requirements Traceability

Source of requirements: `docs/lessons/Lesson 00 - Project 1 - Campus Events Management System SRS v1.4.0.md`.

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | 2026-12-08: `dotnet build` 0 errors; `dotnet test` 1/1 passed | **PARTIAL** | EF Core, Identity, deployment still to come |
| SRS §9.2 | `GET /Events` → `EventsController.Index` → Razor → HTML | 2026-12-08: `GET /Events` → 200 `text/html; charset=utf-8`; `/Events/NoSuchAction` → 404 | **VERIFIED** | Lesson 1 slice |
