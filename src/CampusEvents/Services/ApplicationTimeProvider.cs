namespace CampusEvents.Services;

/// <summary>
/// Lesson 9 application-time policy: keeps the injected UTC clock but interprets local
/// wall-clock time in an explicitly configured zone instead of the server's own zone.
/// Configure <c>Application:TimeZoneId</c> only after the zone and DST policy are approved;
/// until then the host zone is used and the policy is BLOCKED—POLICY UNDECIDED.
/// </summary>
public sealed class ApplicationTimeProvider : TimeProvider
{
	public const string ConfigurationKey = "Application:TimeZoneId";

	private readonly TimeProvider _utcClock;
	private readonly TimeZoneInfo _zone;

	public ApplicationTimeProvider(TimeProvider utcClock, TimeZoneInfo zone)
	{
		_utcClock = utcClock;
		_zone = zone;
	}

	public override TimeZoneInfo LocalTimeZone => _zone;

	public override DateTimeOffset GetUtcNow() => _utcClock.GetUtcNow();

	public override long GetTimestamp() => _utcClock.GetTimestamp();

	public override long TimestampFrequency => _utcClock.TimestampFrequency;

	/// <summary>
	/// Validates the configured identifier at startup. An unknown identifier stops the
	/// application instead of silently falling back to the server's zone.
	/// </summary>
	public static TimeProvider Create(string? timeZoneId, TimeProvider utcClock)
	{
		if (string.IsNullOrWhiteSpace(timeZoneId))
		{
			return utcClock;
		}

		try
		{
			return new ApplicationTimeProvider(utcClock, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim()));
		}
		catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
		{
			throw new InvalidOperationException(
				$"Configuration value '{ConfigurationKey}' names an unknown or invalid time zone.", exception);
		}
	}
}
