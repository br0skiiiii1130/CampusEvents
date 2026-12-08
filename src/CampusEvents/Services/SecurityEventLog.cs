namespace CampusEvents.Services;

/// <summary>
/// Bounded security-event record:
/// occurred_at_utc | actor_user_id | action | target_type | target_id | outcome | trace_id.
/// Only identifiers and outcome categories are written: never rosters, emails, passwords,
/// cookies or connection details. The actor is always the server-resolved principal.
/// </summary>
public static class SecurityEventLog
{
	public static void Write(
		ILogger logger, TimeProvider timeProvider, LogLevel level,
		string action, string? actorUserId, string targetType, string targetId,
		string outcome, string traceId)
	{
		logger.Log(level,
			"Security action {Action} by {ActorUserId} on {TargetType}/{TargetId}: {Outcome}; trace {TraceId}; occurred_at_utc {OccurredAtUtc}",
			action, actorUserId ?? "anonymous", targetType, targetId, outcome, traceId,
			timeProvider.GetUtcNow().ToString("O"));
	}
}
