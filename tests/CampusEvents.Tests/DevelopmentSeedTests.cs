using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class DevelopmentSeedTests
{
	private const string SeedOrganizerId = "seed-organizer-001";

	public enum PreState { Empty, UnrelatedEventAndAcademic, OneSampleEvent }

	[Theory]
	[InlineData(PreState.Empty)]
	[InlineData(PreState.UnrelatedEventAndAcademic)]
	[InlineData(PreState.OneSampleEvent)]
	public async Task SeedAsync_IsIdempotentWithEmptyAndPartialDevelopmentData(PreState preState)
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "UTC-04", "UTC-04"));
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var expectedOtherOwnerEvents = 0;

		await using (var arrange = database.CreateContext())
		{
			if (preState == PreState.UnrelatedEventAndAcademic)
			{
				var academic = new Category { Name = "Academic" };
				var other = new ApplicationUser { Id = "other-owner", DisplayName = "Other" };
				arrange.AddRange(academic, other);
				await arrange.SaveChangesAsync();
				arrange.Events.Add(new Event
				{
					Title = "Unrelated", Description = "d", Location = "l", StartDateTime = now.AddDays(1),
					EndDateTime = now.AddDays(1).AddHours(1), Capacity = 5, Status = EventStatus.Published,
					CreatedAt = now, CategoryId = academic.Id, OrganizerId = other.Id
				});
				await arrange.SaveChangesAsync();
				expectedOtherOwnerEvents = 1;
			}
			else if (preState == PreState.OneSampleEvent)
			{
				var career = new Category { Name = "Career" };
				var seedOwner = new ApplicationUser { Id = SeedOrganizerId, DisplayName = "Campus Events Office" };
				arrange.AddRange(career, seedOwner);
				await arrange.SaveChangesAsync();
				arrange.Events.Add(new Event
				{
					Title = "Career Networking Lunch", Description = "Pre-existing", Location = "Kept Location",
					StartDateTime = now.AddDays(5), EndDateTime = now.AddDays(5).AddHours(2), Capacity = 7,
					Status = EventStatus.Published, CreatedAt = now, CategoryId = career.Id, OrganizerId = seedOwner.Id
				});
				await arrange.SaveChangesAsync();
			}
		}

		for (var run = 0; run < 2; run++)
		{
			await using var seedContext = database.CreateContext();
			await DbInitializer.SeedAsync(seedContext, clock);
		}

		await using var verify = database.CreateContext();
		Assert.Equal(3, await verify.Categories.CountAsync());
		Assert.Equal(5, await verify.Events.CountAsync(item => item.OrganizerId == SeedOrganizerId));
		Assert.Equal(5, await verify.Events.Where(item => item.OrganizerId == SeedOrganizerId).Select(item => item.Title).Distinct().CountAsync());
		Assert.Equal(expectedOtherOwnerEvents, await verify.Events.CountAsync(item => item.OrganizerId != SeedOrganizerId));
		if (preState == PreState.OneSampleEvent)
		{
			var kept = await verify.Events.SingleAsync(item => item.Title == "Career Networking Lunch");
			Assert.Equal("Kept Location", kept.Location);
			Assert.Equal(7, kept.Capacity);
		}
	}
}
