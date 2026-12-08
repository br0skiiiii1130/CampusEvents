using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>
/// Lesson 9 application-time policy. "Eastern Standard Time" is a test fixture only. It is
/// NOT an approved CEMS zone; the deployment policy remains BLOCKED—POLICY UNDECIDED.
/// </summary>
public class ApplicationTimePolicyTests
{
	private const string FixtureZone = "Eastern Standard Time";

	/// <summary>A UTC clock whose own "server" zone (UTC+09) deliberately differs from the application zone.</summary>
	private static FakeTimeProvider HostClock(DateTimeOffset utcNow)
	{
		var clock = new FakeTimeProvider(utcNow);
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
			"CemsHostUtcPlus9", TimeSpan.FromHours(9), "Host UTC+09", "Host UTC+09"));
		return clock;
	}

	[Fact]
	public void ConfiguredZone_ConvertsInjectedUtcClock_IgnoringServerZone()
	{
		var host = HostClock(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		var appTime = ApplicationTimeProvider.Create(FixtureZone, host);

		Assert.Equal(new DateTime(2026, 4, 16, 1, 0, 0), host.GetLocalNow().DateTime); // server zone
		Assert.Equal(new DateTime(2026, 4, 15, 12, 0, 0), appTime.GetLocalNow().DateTime); // application zone
		Assert.Equal(host.GetUtcNow(), appTime.GetUtcNow());
	}

	[Fact]
	public void UnconfiguredZone_UsesHostClockUnchanged()
	{
		var host = HostClock(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		Assert.Same(host, ApplicationTimeProvider.Create(null, host));
		Assert.Same(host, ApplicationTimeProvider.Create("  ", host));
	}

	[Theory]
	// Spring forward: 02:00–02:59 local does not occur on 2026-03-08.
	[InlineData("2026-03-08T06:59:59Z", "2026-03-08T01:59:59", -5)]
	[InlineData("2026-03-08T07:00:00Z", "2026-03-08T03:00:00", -4)]
	// Fall back: 01:30 local occurs twice on 2026-11-01, with different offsets.
	[InlineData("2026-11-01T05:30:00Z", "2026-11-01T01:30:00", -4)]
	[InlineData("2026-11-01T06:30:00Z", "2026-11-01T01:30:00", -5)]
	public void DaylightSavingTransitions_FollowConfiguredZoneRules(string utc, string expectedLocal, int expectedOffsetHours)
	{
		var appTime = ApplicationTimeProvider.Create(FixtureZone, HostClock(DateTimeOffset.Parse(utc)));
		var local = appTime.GetLocalNow();

		Assert.Equal(DateTime.Parse(expectedLocal), local.DateTime);
		Assert.Equal(TimeSpan.FromHours(expectedOffsetHours), local.Offset);
	}

	[Fact]
	public void UnknownZone_FailsValidation()
	{
		var error = Assert.Throws<InvalidOperationException>(() =>
			ApplicationTimeProvider.Create("Not/A_Real_Zone", TimeProvider.System));
		Assert.Contains(ApplicationTimeProvider.ConfigurationKey, error.Message);
	}

	[Fact]
	public async Task UnknownZone_StopsApplicationStartup()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			builder.UseSetting(ApplicationTimeProvider.ConfigurationKey, "Not/A_Real_Zone");
			string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
			builder.UseContentRoot(Path.Combine(solutionRoot, "src", "CampusEvents"));
		});

		var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
		Assert.Contains(ApplicationTimeProvider.ConfigurationKey, error.ToString());
	}

	[Fact]
	public async Task RegistrationEligibility_UsesConfiguredZone_OnBothSidesOfExactStart()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int eventId;
		await using (var db = database.CreateContext())
		{
			var owner = new ApplicationUser { Id = "tz-owner", UserName = "tz-owner@example.test", Email = "tz-owner@example.test", DisplayName = "Owner" };
			db.Users.AddRange(owner,
				new ApplicationUser { Id = "tz-early", UserName = "tz-early@example.test", Email = "tz-early@example.test", DisplayName = "Early" },
				new ApplicationUser { Id = "tz-late", UserName = "tz-late@example.test", Email = "tz-late@example.test", DisplayName = "Late" });
			var category = new Category { Name = "Time Policy" };
			db.Categories.Add(category);
			await db.SaveChangesAsync();
			var item = new Event
			{
				Title = "Wall-clock Start", Description = "Starts 10:00 application time",
				Location = "Hall", CategoryId = category.Id,
				StartDateTime = new DateTime(2026, 5, 1, 10, 0, 0),
				EndDateTime = new DateTime(2026, 5, 1, 11, 0, 0),
				Capacity = 10, CreatedAt = new DateTime(2026, 4, 1), OrganizerId = owner.Id,
				Status = EventStatus.Published
			};
			db.Events.Add(item);
			await db.SaveChangesAsync();
			eventId = item.Id;
		}

		// 13:59:59Z = 09:59:59 EDT (application) but 22:59:59 on the UTC+09 server: still eligible.
		var early = HostClock(new DateTimeOffset(2026, 5, 1, 13, 59, 59, TimeSpan.Zero));
		await using (var db = database.CreateContext())
		{
			var service = new RegistrationService(db, ApplicationTimeProvider.Create(FixtureZone, early));
			Assert.Equal(RegistrationAttemptStatus.Success, await service.TryRegisterAsync("tz-early", eventId));
		}

		// 14:00:00Z = exactly 10:00 EDT: the Event has started, so registration is refused.
		var atStart = HostClock(new DateTimeOffset(2026, 5, 1, 14, 0, 0, TimeSpan.Zero));
		await using (var db = database.CreateContext())
		{
			var service = new RegistrationService(db, ApplicationTimeProvider.Create(FixtureZone, atStart));
			Assert.Equal(RegistrationAttemptStatus.Unavailable, await service.TryRegisterAsync("tz-late", eventId));
		}

		await using (var db = database.CreateContext())
		{
			Assert.Equal(1, db.Registrations.Count(r => r.EventId == eventId));
		}
	}
}
