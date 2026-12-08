using CampusEvents.Controllers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class CatalogExtensionTests
{
	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	[Fact]
	public async Task Details_Published_ReturnsEventWithCategoryAndOrganizer()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int id;
		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Career" };
			var organizer = new ApplicationUser { Id = "published-details-organizer", DisplayName = "Career Office" };
			arrange.AddRange(category, organizer);
			await arrange.SaveChangesAsync();
			var item = new Event
			{
				Title = "Resume Clinic", Description = "Bring a draft.", Location = "Room 1",
				StartDateTime = now.AddDays(3), EndDateTime = now.AddDays(3).AddHours(1), Capacity = 20,
				Status = EventStatus.Published, CreatedAt = now, CategoryId = category.Id, OrganizerId = organizer.Id
			};
			arrange.Events.Add(item);
			await arrange.SaveChangesAsync();
			id = item.Id;
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock, null!)
		{
			ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
		};
		var view = Assert.IsType<ViewResult>(await controller.Details(id));
		var details = Assert.IsType<CampusEvents.ViewModels.EventDetailsViewModel>(view.Model);
		var model = details.EventItem;
		Assert.Equal(0, details.CurrentRegistrationCount);
		Assert.Equal(20, details.RemainingCapacity);
		Assert.Equal(id, model.Id);
		Assert.Equal("Career", model.Category.Name);
		Assert.Equal("Career Office", model.Organizer.DisplayName);
	}

	[Fact]
	public async Task SaveChanges_ZeroCapacity_IsRejectedBySqlServer()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var start = new DateTime(2026, 5, 1, 10, 0, 0);
		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser { Id = "capacity-organizer", DisplayName = "Office" };
			arrange.AddRange(category, organizer);
			await arrange.SaveChangesAsync();
			arrange.Events.Add(new Event
			{
				Title = "Invalid", Description = "d", Location = "l", StartDateTime = start, EndDateTime = start.AddHours(1),
				Capacity = 0, Status = EventStatus.Draft, CreatedAt = start, CategoryId = category.Id, OrganizerId = organizer.Id
			});
			await Assert.ThrowsAsync<DbUpdateException>(() => arrange.SaveChangesAsync());
		}

		await using var verify = database.CreateContext();
		Assert.Equal(0, await verify.Events.CountAsync());
	}
}
