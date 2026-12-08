-- CEMS Lesson 10: contained runtime user for the CEMS web app (TEMPLATE — no real secret here).
-- Run ONLY in the verified free-offer database (cemsdb), connected as the SQL administrator /
-- migration operator, AFTER the reviewed migration has been applied.
-- Replace the placeholder in your SQL client session; never commit the real password.
-- The runtime user gets data access only: no db_owner, no DDL, no server permissions.

CREATE USER [cems_runtime] WITH PASSWORD = '<unique-strong-runtime-password>';
ALTER ROLE db_datareader ADD MEMBER [cems_runtime];
ALTER ROLE db_datawriter ADD MEMBER [cems_runtime];

-- Verification (expected: exactly db_datareader and db_datawriter):
SELECT r.name AS role_name
FROM sys.database_role_members AS m
JOIN sys.database_principals AS r ON r.principal_id = m.role_principal_id
JOIN sys.database_principals AS u ON u.principal_id = m.member_principal_id
WHERE u.name = N'cems_runtime';
