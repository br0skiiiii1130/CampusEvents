# Campus Events Management System (CEMS)

Course Project #1 — server-rendered ASP.NET Core MVC application.

## Prerequisites

- .NET 10.x SDK

## Run from the solution folder

```cmd
dotnet build
dotnet test
dotnet run --project src/CampusEvents
```

If you want to use HTTPS run:

```cmd
dotnet dev-certs https --trust
```

once, from then on only this:

```cmd
dotnet run --project src/CampusEvents --launch-profile https
```

If dependency restore reports a vulnerability, inspect the package advisory. Update the affected direct dependency to a compatible patched version, then rebuild and retest.

```cmd
dotnet package update --vulnerable --project src/CampusEvents
```

Open the URL printed by the application and select Events.

## Current scope

The application serves Home, Privacy, and Events pages through MVC, with shared navigation, project-owned CSS, and a controller-provided event title. It also includes an xUnit test project.

## Database (Lesson 2+)

CEMS uses SQL Server through EF Core. The connection string is **not** committed; set it with User Secrets:

```cmd
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True" --project src\CampusEvents
dotnet ef database update --project src\CampusEvents --startup-project src\CampusEvents -- --environment Development
```

(A full SQL Server instance works too, e.g. `Server=.;Database=CampusEventsDb;Trusted_Connection=True;TrustServerCertificate=True`.)

Tests create and drop their own GUID-named databases. They default to `(localdb)\MSSQLLocalDB`; to use another server set `CEMS_TEST_SQLSERVER` to a **master** connection string, e.g.

```cmd
set "CEMS_TEST_SQLSERVER=Server=.;Database=master;Integrated Security=True;TrustServerCertificate=True"
```

## Classroom accounts (Lesson 4+, Development only)

Development seeding needs two accounts in User Secrets (never commit these):

```cmd
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<strong password>" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<different strong password>" --project src\CampusEvents
```

Passwords need 8+ characters with a digit, a lowercase and an uppercase letter.
