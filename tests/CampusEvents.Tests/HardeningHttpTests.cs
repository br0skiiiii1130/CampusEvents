using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Controllers;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>
/// Lesson 9 hardening regressions: generic faults, account-request budget, Identity lockout,
/// metadata-only HTTP logging, bounded security events, and Event-lock interleavings.
/// All identities, passwords and roster values below are fictional test data.
/// </summary>
public class HardeningHttpTests
{
	private const string Password = "CampusTestPassword1!";
	private const string OwnerEmail = "owner@example.test";
	private const string OtherEmail = "other@example.test";
	private const string AdminEmail = "admin@example.test";
	private const string ParticipantEmail = "roster-person@example.test";

	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("CemsFixedUtcMinus4", TimeSpan.FromHours(-4),
			"CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	private static WebApplicationFactory<Program> CreateHost(
		IsolatedSqlServerDatabase database,
		FakeTimeProvider clock,
		CapturingLoggerProvider? logs = null,
		int permitLimit = 100,
		int windowSeconds = 60)
	{
		return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
			builder.UseContentRoot(Path.Combine(solutionRoot, "src", "CampusEvents"));
			builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["ConnectionStrings:DefaultConnection"] = database.ConnectionString,
				["RateLimiting:AccountPost:PermitLimit"] = permitLimit.ToString(),
				["RateLimiting:AccountPost:WindowSeconds"] = windowSeconds.ToString(),
				["Logging:LogLevel:Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware"] = "Information",
				["Logging:LogLevel:CampusEvents"] = "Information"
			}));
			if (logs is not null)
			{
				builder.ConfigureLogging(logging => logging.AddProvider(logs));
			}
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(database.ConnectionString));
				services.RemoveAll<TimeProvider>();
				services.AddSingleton<TimeProvider>(clock);
				services.AddControllersWithViews().AddApplicationPart(typeof(TestOnlyFaultController).Assembly);
			});
		});
	}

	private static HttpClient Browser(WebApplicationFactory<Program> host) =>
		host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = true,
			BaseAddress = new Uri("https://localhost")
		});

	private static async Task<string> FormTokenAsync(HttpClient browser, string path)
	{
		var response = await browser.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
		Assert.True(match.Success, "Expected the server-rendered antiforgery token.");
		return WebUtility.HtmlDecode(match.Groups[1].Value);
	}

	private static Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, Dictionary<string, string> fields) =>
		browser.PostAsync(path, new FormUrlEncodedContent(fields));

	private static async Task SignInAsync(HttpClient browser, string email)
	{
		var token = await FormTokenAsync(browser, "/Account/Login");
		var response = await PostAsync(browser, "/Account/Login", new Dictionary<string, string>
		{
			["Email"] = email,
			["Password"] = Password,
			["ReturnUrl"] = "/Events",
			["__RequestVerificationToken"] = token
		});
		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		Assert.Equal("/Events", response.Headers.Location!.OriginalString);
	}

	private sealed record Accounts(string OwnerId, string OtherId, string AdminId, string ParticipantId);

	private static async Task<Accounts> AccountsAsync(WebApplicationFactory<Program> host)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);
		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Administrator))).Succeeded);

		async Task<string> Add(string email, string? role)
		{
			var user = new ApplicationUser { UserName = email, Email = email, DisplayName = "Fictional " + email };
			Assert.True((await users.CreateAsync(user, Password)).Succeeded);
			if (role is not null)
			{
				Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
			}
			return user.Id;
		}

		return new Accounts(
			await Add(OwnerEmail, RoleNames.Organizer),
			await Add(OtherEmail, RoleNames.Organizer),
			await Add(AdminEmail, RoleNames.Administrator),
			await Add(ParticipantEmail, null));
	}

	private static async Task<int> EventAsync(IsolatedSqlServerDatabase database, string ownerId, EventStatus status)
	{
		await using var db = database.CreateContext();
		var category = new Category { Name = "Hardening " + Guid.NewGuid().ToString("N")[..8] };
		db.Categories.Add(category);
		await db.SaveChangesAsync();
		var item = new Event
		{
			Title = "Lock Coordination Seminar", Description = "Fictional test Event",
			Location = "Library Room 7", CategoryId = category.Id,
			StartDateTime = new DateTime(2026, 5, 1, 10, 0, 0),
			EndDateTime = new DateTime(2026, 5, 1, 12, 0, 0),
			Capacity = 30, CreatedAt = new DateTime(2026, 4, 1, 9, 0, 0),
			OrganizerId = ownerId, Status = status
		};
		db.Events.Add(item);
		await db.SaveChangesAsync();
		return item.Id;
	}

	private static async Task<int> RegistrationAsync(IsolatedSqlServerDatabase database, string userId, int eventId)
	{
		await using var db = database.CreateContext();
		var registration = new Registration
		{
			UserId = userId, EventId = eventId, CreatedAt = new DateTime(2026, 4, 10, 9, 0, 0)
		};
		db.Registrations.Add(registration);
		await db.SaveChangesAsync();
		return registration.Id;
	}

	// ---------------------------------------------------------------- unexpected errors

	[Fact]
	public async Task UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDiagnostics()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		using var browser = Browser(host);

		var fault = await browser.GetAsync(TestOnlyFaultController.Route);
		Assert.Equal(HttpStatusCode.InternalServerError, fault.StatusCode);
		var html = await fault.Content.ReadAsStringAsync();
		Assert.Contains("Something went wrong", html);
		Assert.Contains("We could not complete your request. Please try again later.", html);
		Assert.Contains("href=\"/Events\"", html);
		Assert.DoesNotContain(TestOnlyFaultController.SecretDetail, html);
		Assert.DoesNotContain("InvalidOperationException", html);
		Assert.DoesNotContain("TestOnlyFaultController", html);
		Assert.DoesNotContain(database.ConnectionString, html);
		Assert.True(fault.Headers.CacheControl?.NoStore ?? false, "Error content must not be cached.");

		var direct = await browser.GetAsync("/Home/Error");
		Assert.Equal(HttpStatusCode.InternalServerError, direct.StatusCode);
		Assert.Contains("Something went wrong", await direct.Content.ReadAsStringAsync());
	}

	[Fact]
	public async Task CancelledEventDetails_RemainVisibleByDirectLink_WithoutRegistrationForm()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		var accounts = await AccountsAsync(host);
		var eventId = await EventAsync(database, accounts.OwnerId, EventStatus.Cancelled);
		using var browser = Browser(host);
		await SignInAsync(browser, ParticipantEmail);

		var details = await browser.GetAsync($"/Events/Details/{eventId}");
		Assert.Equal(HttpStatusCode.OK, details.StatusCode);
		var html = await details.Content.ReadAsStringAsync();
		Assert.Contains("This Event has been cancelled.", html);
		Assert.DoesNotContain($"/Registrations/Register/{eventId}", html);

		var catalog = await (await browser.GetAsync("/Events")).Content.ReadAsStringAsync();
		Assert.DoesNotContain($"/Events/Details/{eventId}\"", catalog);
	}

	[Theory]
	[InlineData(EventStatus.Draft)]
	[InlineData(EventStatus.Cancelled)]
	public async Task ForeignOrganizer_NonPublishedEventRequests_Return404WithoutDisclosingDetails(EventStatus status)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		var accounts = await AccountsAsync(host);
		var eventId = await EventAsync(database, accounts.OwnerId, status);
		using var browser = Browser(host);
		await SignInAsync(browser, OtherEmail); // Organizer-only, not the owner.

		var paths = new List<string> { $"/Events/Edit/{eventId}", $"/Events/Registrations/{eventId}" };
		if (status == EventStatus.Draft)
		{
			paths.Add($"/Events/Details/{eventId}");  // Draft is never public.
			paths.Add($"/Events/Delete/{eventId}");
		}
		foreach (var path in paths)
		{
			var response = await browser.GetAsync(path);
			Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{path} returned {(int)response.StatusCode}");
			var html = await response.Content.ReadAsStringAsync();
			Assert.DoesNotContain("Lock Coordination Seminar", html);
			Assert.DoesNotContain("Fictional test Event", html);
			Assert.DoesNotContain("Library Room 7", html);
			Assert.DoesNotContain(accounts.OwnerId, html);
		}

		// The owner still reaches the same Event, so the 404 is the owner predicate, not a missing row.
		using var owner = Browser(host);
		await SignInAsync(owner, OwnerEmail);
		var own = await owner.GetAsync($"/Events/Registrations/{eventId}");
		Assert.Equal(HttpStatusCode.OK, own.StatusCode);
	}

	// ---------------------------------------------------------------- account request budget

	[Fact]
	public async Task AccountPosts_ExceedBudget_Return429_RejectedCreateWritesNoUser_AndBudgetReplenishes()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock(), permitLimit: 2, windowSeconds: 2);
		using var browser = Browser(host);

		var token = await FormTokenAsync(browser, "/Account/Login");
		Dictionary<string, string> BadLogin() => new()
		{
			["Email"] = "nobody@example.test", ["Password"] = "WrongPassword1", ["__RequestVerificationToken"] = token
		};

		// Initial requests: allowed, ordinary generic Identity refusal (HTTP 200 form).
		for (var i = 0; i < 2; i++)
		{
			var allowed = await PostAsync(browser, "/Account/Login", BadLogin());
			Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
			Assert.Contains("Invalid login attempt.", await allowed.Content.ReadAsStringAsync());
		}

		// Budget exhausted: HTTP 429 with safe retry guidance and metadata.
		var limited = await PostAsync(browser, "/Account/Login", BadLogin());
		Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
		Assert.True(limited.Headers.Contains("Retry-After"));
		var limitedHtml = await limited.Content.ReadAsStringAsync();
		Assert.Contains("Too many attempts. Please try again later.", limitedHtml);
		Assert.Contains("<h1>Too many attempts</h1>", limitedHtml);

		// Register has its own partition: two allowed invalid posts, then a valid create is refused.
		var registerToken = await FormTokenAsync(browser, "/Account/Register");
		Dictionary<string, string> Register(string email, string confirm) => new()
		{
			["DisplayName"] = "Budget Tester", ["Email"] = email, ["Password"] = Password,
			["ConfirmPassword"] = confirm, ["__RequestVerificationToken"] = registerToken
		};
		for (var i = 0; i < 2; i++)
		{
			var invalid = await PostAsync(browser, "/Account/Register", Register("invalid@example.test", "Mismatch1"));
			Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
		}
		var rejectedCreate = await PostAsync(browser, "/Account/Register", Register("rejected@example.test", Password));
		Assert.Equal(HttpStatusCode.TooManyRequests, rejectedCreate.StatusCode);
		await using (var db = database.CreateContext())
		{
			Assert.False(await db.Users.AnyAsync(u => u.Email == "rejected@example.test"));
		}

		// Window replenished (2-second test window): normal account creation is restored.
		await Task.Delay(TimeSpan.FromSeconds(2.5));
		var recovered = await PostAsync(browser, "/Account/Register", Register("recovered@example.test", Password));
		Assert.Equal(HttpStatusCode.Redirect, recovered.StatusCode);
		await using (var db = database.CreateContext())
		{
			Assert.True(await db.Users.AnyAsync(u => u.Email == "recovered@example.test"));
			Assert.False(await db.Users.AnyAsync(u => u.Email == "rejected@example.test"));
		}
	}

	[Fact]
	public async Task RateLimitPolicy_AppliesToAccountFormPostsOnly()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		_ = host.Server; // Start the host so endpoints are built.

		var endpoints = host.Services.GetRequiredService<EndpointDataSource>().Endpoints;
		string? Policy(Type controller, string action, string method)
		{
			var endpoint = endpoints.Single(e =>
				e.Metadata.GetMetadata<ControllerActionDescriptor>() is { } d &&
				d.ControllerTypeInfo.AsType() == controller && d.ActionName == action &&
				(e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods.Contains(method) ?? false));
			return endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
		}

		Assert.Equal("account-post", Policy(typeof(AccountController), "Login", "POST"));
		Assert.Equal("account-post", Policy(typeof(AccountController), "Register", "POST"));
		Assert.Null(Policy(typeof(AccountController), "Login", "GET"));
		Assert.Null(Policy(typeof(AccountController), "Register", "GET"));
		Assert.Null(Policy(typeof(RegistrationsController), "Register", "POST"));
	}

	// ---------------------------------------------------------------- Identity lockout

	[Fact]
	public async Task RepeatedFailedLogins_LockAccount_WithGenericFeedback_UntilUnlocked()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		var accounts = await AccountsAsync(host);
		using var browser = Browser(host);
		var token = await FormTokenAsync(browser, "/Account/Login");

		Dictionary<string, string> Login(string email, string password) => new()
		{
			["Email"] = email, ["Password"] = password, ["ReturnUrl"] = "/Events", ["__RequestVerificationToken"] = token
		};

		string? unknownAccountMessage = null;
		var unknown = await PostAsync(browser, "/Account/Login", Login("missing@example.test", "WrongPassword1"));
		unknownAccountMessage = Regex.Match(await unknown.Content.ReadAsStringAsync(), "Invalid login attempt[^<]*").Value;

		for (var i = 0; i < 5; i++)
		{
			var failed = await PostAsync(browser, "/Account/Login", Login(ParticipantEmail, "WrongPassword1"));
			Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
		}

		// Correct password while locked: refused with the same generic message (no enumeration).
		var locked = await PostAsync(browser, "/Account/Login", Login(ParticipantEmail, Password));
		Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
		var lockedMessage = Regex.Match(await locked.Content.ReadAsStringAsync(), "Invalid login attempt[^<]*").Value;
		Assert.False(string.IsNullOrEmpty(lockedMessage));
		Assert.Equal(unknownAccountMessage, lockedMessage);

		using (var scope = host.Services.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			var user = await users.FindByIdAsync(accounts.ParticipantId);
			Assert.True(await users.IsLockedOutAsync(user!));

			// Operator recovery path: clear the lockout end and failure count.
			Assert.True((await users.SetLockoutEndDateAsync(user!, null)).Succeeded);
			Assert.True((await users.ResetAccessFailedCountAsync(user!)).Succeeded);
		}

		var restored = await PostAsync(browser, "/Account/Login", Login(ParticipantEmail, Password));
		Assert.Equal(HttpStatusCode.Redirect, restored.StatusCode);
	}

	// ---------------------------------------------------------------- HTTP logging

	[Fact]
	public async Task HttpLogging_RecordsMetadataFor200_429_500_WithoutSensitiveValues()
	{
		const string SecretPassword = "Fict1onalPasswordValue";
		const string SecretQuery = "FictionalQueryValue987";
		const string SecretCookie = "FictionalCookieValue654";

		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = CreateHost(database, FixedClock(), logs, permitLimit: 1, windowSeconds: 60);
		using var browser = Browser(host);

		var get = new HttpRequestMessage(HttpMethod.Get, "/Events?search=" + SecretQuery);
		get.Headers.Add("Cookie", "fictional=" + SecretCookie);
		Assert.Equal(HttpStatusCode.OK, (await browser.SendAsync(get)).StatusCode);

		var token = await FormTokenAsync(browser, "/Account/Login");
		Dictionary<string, string> Login() => new()
		{
			["Email"] = "nobody@example.test", ["Password"] = SecretPassword, ["__RequestVerificationToken"] = token
		};
		Assert.Equal(HttpStatusCode.OK, (await PostAsync(browser, "/Account/Login", Login())).StatusCode);
		Assert.Equal(HttpStatusCode.TooManyRequests, (await PostAsync(browser, "/Account/Login", Login())).StatusCode);
		Assert.Equal(HttpStatusCode.InternalServerError, (await browser.GetAsync(TestOnlyFaultController.Route)).StatusCode);

		var http = logs.Entries
			.Where(e => e.Category == "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware")
			.Select(e => e.Message)
			.ToList();

		// Logging is enabled and produced the expected entries (absence alone proves nothing).
		Assert.Contains(http, m => m.Contains("GET") && m.Contains("/Events") && m.Contains("200") && m.Contains("Duration"));
		Assert.Contains(http, m => m.Contains("POST") && m.Contains("/Account/Login") && m.Contains("429"));
		Assert.Contains(http, m => m.Contains("500"));

		var all = string.Join("\n", http);
		Assert.DoesNotContain(SecretPassword, all);
		Assert.DoesNotContain(SecretQuery, all);
		Assert.DoesNotContain(SecretCookie, all);
		Assert.DoesNotContain(token, all);
		Assert.DoesNotContain("nobody@example.test", all);
		Assert.DoesNotContain("FictionalFaultDetail", all);

		// No password appears in any captured log category.
		Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(SecretPassword));
	}

	// ---------------------------------------------------------------- security events

	[Fact]
	public async Task SecurityEvents_RecordServerResolvedActorAndOutcome_WithoutRosterOrSecrets()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var logs = new CapturingLoggerProvider();
		using var host = CreateHost(database, FixedClock(), logs);
		var accounts = await AccountsAsync(host);
		var eventId = await EventAsync(database, accounts.OwnerId, EventStatus.Published);
		await RegistrationAsync(database, accounts.ParticipantId, eventId);

		// (a) Ordinary Organizer requests a foreign roster: refused, no roster disclosed.
		using (var other = Browser(host))
		{
			await SignInAsync(other, OtherEmail);
			var denied = await other.GetAsync($"/Events/Registrations/{eventId}");
			Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
			Assert.DoesNotContain(ParticipantEmail, await denied.Content.ReadAsStringAsync());
		}

		// (b) Administrator grants Organizer membership; the actor comes from the cookie, not the form.
		using (var admin = Browser(host))
		{
			await SignInAsync(admin, AdminEmail);
			var token = await FormTokenAsync(admin, "/AdminUsers");
			var grant = await PostAsync(admin, $"/AdminUsers/GrantOrganizer/{accounts.ParticipantId}", new Dictionary<string, string>
			{
				["__RequestVerificationToken"] = token,
				["ActorId"] = accounts.OwnerId // Forged body value must be ignored.
			});
			Assert.Equal(HttpStatusCode.Redirect, grant.StatusCode);

			var missing = await PostAsync(admin, "/AdminUsers/GrantOrganizer/missing-user-id",
				new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
			Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
		}

		var security = logs.Entries.Where(e => e.Message.StartsWith("Security action")).Select(e => e.Message).ToList();
		Assert.Contains(security, m => m.Contains("RosterAccess") && m.Contains(accounts.OtherId) &&
			m.Contains($"Event/{eventId}") && m.Contains("DeniedNotFoundOrForeign"));
		Assert.Contains(security, m => m.Contains("OrganizerGrant") && m.Contains($"by {accounts.AdminId} ") &&
			m.Contains($"User/{accounts.ParticipantId}") && m.Contains("Succeeded"));
		Assert.DoesNotContain(security, m => m.Contains("OrganizerGrant") && m.Contains($"by {accounts.OwnerId} "));
		Assert.Contains(security, m => m.Contains("OrganizerGrant") && m.Contains("missing-user-id") && m.Contains("DeniedNotFound"));
		Assert.DoesNotContain(security, m => m.Contains("missing-user-id") && m.Contains("Succeeded"));
		Assert.All(security, m =>
		{
			Assert.DoesNotContain(ParticipantEmail, m);
			Assert.DoesNotContain(Password, m);
			Assert.Contains("trace ", m);
		});
	}

	// ---------------------------------------------------------------- lock interleavings

	public enum LockedOperation { Publish, OrganizerCancel, AdministratorCancel, RegistrationCancel, Register }

	[Theory]
	[InlineData(LockedOperation.Publish, true)]
	[InlineData(LockedOperation.Publish, false)]
	[InlineData(LockedOperation.OrganizerCancel, true)]
	[InlineData(LockedOperation.OrganizerCancel, false)]
	[InlineData(LockedOperation.AdministratorCancel, true)]
	[InlineData(LockedOperation.AdministratorCancel, false)]
	[InlineData(LockedOperation.RegistrationCancel, true)]
	[InlineData(LockedOperation.RegistrationCancel, false)]
	[InlineData(LockedOperation.Register, true)]
	[InlineData(LockedOperation.Register, false)]
	public async Task LockedWriters_WaitForEventRowLock_AndDecideFromCommittedState(LockedOperation operation, bool competingChangeFirst)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database, FixedClock());
		var accounts = await AccountsAsync(host);
		var status = operation == LockedOperation.Publish ? EventStatus.Draft : EventStatus.Published;
		var eventId = await EventAsync(database, accounts.OwnerId, status);
		var registrationId = operation == LockedOperation.RegistrationCancel
			? await RegistrationAsync(database, accounts.ParticipantId, eventId)
			: 0;

		using var browser = Browser(host);
		var (actor, path) = operation switch
		{
			LockedOperation.Publish => (OwnerEmail, $"/Events/Publish/{eventId}"),
			LockedOperation.OrganizerCancel => (OwnerEmail, $"/Events/Cancel/{eventId}"),
			LockedOperation.AdministratorCancel => (AdminEmail, $"/Admin/CancelEvent/{eventId}?page=1&pageSize=10"),
			LockedOperation.RegistrationCancel => (ParticipantEmail, $"/Registrations/Cancel/{registrationId}"),
			_ => (ParticipantEmail, $"/Registrations/Register/{eventId}")
		};
		await SignInAsync(browser, actor);
		var token = await FormTokenAsync(browser, "/Events");

		// (1) The holder transaction acquires the Event row lock first.
		await using var holder = new SqlConnection(database.ConnectionString);
		await holder.OpenAsync();
		await using var holderTransaction = (SqlTransaction)await holder.BeginTransactionAsync();
		await using (var lockCommand = new SqlCommand(
			"SELECT [Id] FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = @id; SELECT @@SPID;", holder, holderTransaction))
		{
			lockCommand.Parameters.AddWithValue("@id", eventId);
			await using var reader = await lockCommand.ExecuteReaderAsync();
			Assert.True(await reader.ReadAsync());
			await reader.NextResultAsync();
			await reader.ReadAsync();
			var holderSpid = Convert.ToInt32(reader.GetValue(0));
			await reader.CloseAsync();

			// (2) Start the request, then observe it blocked on the holder through SQL Server, not elapsed time.
			var request = PostAsync(browser, path, new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
			try
			{
				var blocked = await WaitForBlockedRequestAsync(database.ConnectionString, holderSpid, request);
				Assert.True(blocked, "INCONCLUSIVE: no request was observed waiting on the Event-row lock.");
				Assert.False(request.IsCompleted, "The writer must not decide before the Event lock is released.");

				// (3) The competing writer either commits its change first or releases with no change.
				if (competingChangeFirst)
				{
					var sql = operation == LockedOperation.Register
						? "UPDATE [Events] SET [Status] = @cancelled WHERE [Id] = @id"
						: "UPDATE [Events] SET [StartDateTime] = '2026-04-15T11:00:00', [EndDateTime] = '2026-04-15T13:00:00' WHERE [Id] = @id";
					await using var change = new SqlCommand(sql, holder, holderTransaction);
					change.Parameters.AddWithValue("@id", eventId);
					change.Parameters.AddWithValue("@cancelled", (int)EventStatus.Cancelled);
					Assert.Equal(1, await change.ExecuteNonQueryAsync());
				}
				await holderTransaction.CommitAsync();
			}
			finally
			{
				if (holderTransaction.Connection is not null)
				{
					await holderTransaction.RollbackAsync();
				}
			}

			// (4) The released writer completes with a controlled redirect.
			var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
			Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		}

		// (5) A fresh context reads the committed state.
		await using var db = database.CreateContext();
		var item = await db.Events.AsNoTracking().SingleAsync(e => e.Id == eventId);
		Assert.Equal(accounts.OwnerId, item.OrganizerId);
		switch (operation)
		{
			case LockedOperation.Publish:
				Assert.Equal(competingChangeFirst ? EventStatus.Draft : EventStatus.Published, item.Status);
				break;
			case LockedOperation.OrganizerCancel:
			case LockedOperation.AdministratorCancel:
				Assert.Equal(competingChangeFirst ? EventStatus.Published : EventStatus.Cancelled, item.Status);
				break;
			case LockedOperation.RegistrationCancel:
				Assert.Equal(competingChangeFirst, await db.Registrations.AnyAsync(r => r.Id == registrationId));
				break;
			case LockedOperation.Register:
				var count = await db.Registrations.CountAsync(r => r.EventId == eventId && r.UserId == accounts.ParticipantId);
				Assert.Equal(competingChangeFirst ? 0 : 1, count);
				Assert.True(count <= item.Capacity);
				break;
		}
	}

	private static async Task<bool> WaitForBlockedRequestAsync(string connectionString, int holderSpid, Task pending)
	{
		await using var observer = new SqlConnection(connectionString);
		await observer.OpenAsync();
		var deadline = DateTime.UtcNow.AddSeconds(20);
		while (DateTime.UtcNow < deadline && !pending.IsCompleted)
		{
			await using var command = new SqlCommand(
				"SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @spid", observer);
			command.Parameters.AddWithValue("@spid", holderSpid);
			if (Convert.ToInt32(await command.ExecuteScalarAsync()) > 0)
			{
				return true;
			}
			await Task.Delay(25);
		}
		return false;
	}
}

/// <summary>Test-only controlled fault; registered only in the integration-test host.</summary>
[Route(Route)]
public sealed class TestOnlyFaultController : Controller
{
	public const string Route = "__test-only/fault";
	public const string SecretDetail = "FictionalFaultDetail C:\\secret\\path Server=fictional;Password=fictional";

	[HttpGet]
	public IActionResult Index() => throw new InvalidOperationException(SecretDetail);
}

/// <summary>Restricted in-memory sink for captured diagnostic messages.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
	public ConcurrentQueue<(string Category, LogLevel Level, string Message)> Queue { get; } = new();

	public IReadOnlyList<(string Category, LogLevel Level, string Message)> Entries => Queue.ToArray();

	public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Queue);

	public void Dispose() { }

	private sealed class CapturingLogger(string category, ConcurrentQueue<(string, LogLevel, string)> queue) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter) => queue.Enqueue((category, logLevel, formatter(state, exception)));
	}
}
