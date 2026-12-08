# CEMS — Recovery runbook and security incident playbook

Restored data and diagnostic logs contain participant information. Treat them as sensitive data. Do not copy them into tickets, chat or this repository.

## RPO / RTO

| Objective | Approved value | Owner |
| --- | --- | --- |
| Recovery point objective (max tolerable data loss) | **Not yet approved** | Institution's data owner with the DBA |
| Recovery time objective (time to usable service) | **Not yet approved** | Operations owner |

Why this matters for CEMS: losing current Registration rows changes seat counts and what participants expect, even when the application restarts normally.

## Runbook — CEMS outage or HTTP 500

Begin with **non-destructive** checks, using the minimum privilege needed.

1. **Health.** Does `GET /Events` respond? Note the status and the time.
2. **Correlation.** Users see a generic error page with a "Reference" ID. Search the restricted application log for that trace ID, and check HTTP logging entries (method, path, status, duration).
3. **Current artifact.** Which commit and ZIP SHA-256 is deployed? Compare it with the SOP release record.
4. **Database identity.** Is the app pointed at the expected server and database? Check the setting *name* and target, never by printing the secret.
5. **Connectivity.** Check the SQL firewall rules, which should be the Web App outbound IPs only. Check the server state and whether the free-offer limits are exhausted. Look for login failures for the runtime principal.
6. **Migration mismatch.** As the migration operator, compare `__EFMigrationsHistory` with the migrations in the deployed commit. A missing migration means applying the reviewed idempotent script. Never let the app migrate itself.
7. **Escalate** to the DBA or host operator if the database is unavailable or corrupt. Record each observation with its time.

### Isolated restore sequence (authorized by the DBA or host operator)

1. Choose the recovery point, for example an Azure SQL point-in-time restore. Restore it to a **separate** database name; never overwrite the live one during diagnosis.
2. Read back from the restored database:
   - sample Events: counts by `Status`, and future Published Events;
   - current Registrations: counts per Event no greater than `Capacity`, and no duplicate (UserId, EventId);
   - Identity: `AspNetUsers` count, `AspNetUserRoles` for the Administrator and Organizer roles;
   - Categories: unique names, every `Event.CategoryId` resolves;
   - `__EFMigrationsHistory`: the latest migration matches the deployed code.
3. Decide with the data owner whether to repoint the app, which is a configuration change through App Service settings. Record the data lost between the recovery point and the incident.
4. Dispose of temporary restored copies according to the host's policy.

Rehearsal status: **NOT EXECUTED.** Run a restore to a separate database, or a tabletop exercise, and record the operators, date, observations and next actions here.

## Playbook — Administrator self-grant followed by foreign roster access

**Scenario.** An Administrator account unexpectedly grants itself Organizer membership, then opens another Organizer's Event roster.

1. **Detection.** The log shows `Security action OrganizerGrant by {X} on User/{X}: Succeeded`, then `RosterAccess by {X} ... SucceededDualRoleForeign`. The actor and target IDs match, which makes it a self-grant.
2. **Initial triage.** The security/operations owner confirms with the account holder through a known channel, not by replying to the session.
3. **Containment.**
   - Remove the Organizer role, using another Administrator or the database operator.
   - Lock the account by setting `LockoutEnd`.
   - Rotate the account's security stamp, which invalidates its cookies at the next validation.
   - If you suspect broad cookie or key compromise, the host security owner decides whether to rotate the Data Protection key ring, which signs everyone out.
4. **Preservation.** Export only the bounded security-event lines (action, actor, target, outcome, trace ID) and HTTP metadata for the time window. Do not export roster contents.
5. **Investigation.** The security owner leads. Determine the access path (stolen password, shared session, insider). Check for other grants, cancellations or roster views by the same actor.
6. **Credentials.** Decide on a password reset and on rotating the SQL runtime credential if host access is suspected.
7. **Privacy escalation.** Rosters expose names and emails, so the privacy owner decides on notification. The developer does not invent recipients or deadlines; institutional policy applies.
8. **Recovery.** Restore controlled access and confirm the role membership of every Administrator and Organizer.
9. **Post-incident review.** Document the timeline, root cause and control improvements, for example a second-person approval for Administrator self-grants or alerts on `OrganizerGrant` where actor equals target.
