using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CampusEvents.Tests;

/// <summary>Lesson 10 safe first-Administrator bootstrap (console-only, refuses once an Administrator exists).</summary>
public class AdministratorBootstrapTests
{
	private const string Password = "BootstrapTestPassword1";

	private static WebApplicationFactory<Program> CreateHost(IsolatedSqlServerDatabase database) =>
		new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			string solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
			builder.UseContentRoot(Path.Combine(solutionRoot, "src", "CampusEvents"));
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(database.ConnectionString));
			});
		});

	private static IConfiguration Settings(string? email, string? password) =>
		new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
		{
			["BootstrapAdministrator:Email"] = email,
			["BootstrapAdministrator:Password"] = password,
			["BootstrapAdministrator:DisplayName"] = "First Admin"
		}).Build();

	private static async Task<List<string>> AdministratorEmailsAsync(WebApplicationFactory<Program> host)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		return (await users.GetUsersInRoleAsync(RoleNames.Administrator)).Select(u => u.Email!).ToList();
	}

	[Fact]
	public async Task EmptyDatabase_CreatesFirstAdministrator_ThenRefusesAnySecond()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);

		var first = await AdministratorBootstrap.RunAsync(host.Services, Settings("first-admin@example.test", Password), NullLogger.Instance);
		Assert.Equal(AdministratorBootstrap.Outcome.Created, first);
		Assert.Equal(0, AdministratorBootstrap.ToExitCode(first));
		Assert.Equal(new[] { "first-admin@example.test" }, await AdministratorEmailsAsync(host));

		var second = await AdministratorBootstrap.RunAsync(host.Services, Settings("intruder@example.test", Password), NullLogger.Instance);
		Assert.Equal(AdministratorBootstrap.Outcome.AdministratorAlreadyExists, second);
		Assert.NotEqual(0, AdministratorBootstrap.ToExitCode(second));
		Assert.Equal(new[] { "first-admin@example.test" }, await AdministratorEmailsAsync(host));
		await using var db = database.CreateContext();
		Assert.False(await db.Users.AnyAsync(u => u.Email == "intruder@example.test"));
	}

	[Fact]
	public async Task ExistingAccount_IsPromoted_WithoutChangingItsPassword()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		using (var scope = host.Services.CreateScope())
		{
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			var existing = new ApplicationUser { UserName = "existing@example.test", Email = "existing@example.test", DisplayName = "Existing" };
			Assert.True((await users.CreateAsync(existing, "ExistingPassword1")).Succeeded);
		}

		var outcome = await AdministratorBootstrap.RunAsync(host.Services, Settings("existing@example.test", "IgnoredPassword1"), NullLogger.Instance);
		Assert.Equal(AdministratorBootstrap.Outcome.PromotedExistingAccount, outcome);
		Assert.Equal(0, AdministratorBootstrap.ToExitCode(outcome));

		using var check = host.Services.CreateScope();
		var manager = check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var user = await manager.FindByEmailAsync("existing@example.test");
		Assert.True(await manager.IsInRoleAsync(user!, RoleNames.Administrator));
		Assert.True(await manager.CheckPasswordAsync(user!, "ExistingPassword1"));
	}

	[Theory]
	[InlineData(null, Password)]
	[InlineData("admin@example.test", null)]
	[InlineData("  ", Password)]
	public async Task MissingConfiguration_WritesNothing(string? email, string? password)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);

		var outcome = await AdministratorBootstrap.RunAsync(host.Services, Settings(email, password), NullLogger.Instance);
		Assert.Equal(AdministratorBootstrap.Outcome.MissingConfiguration, outcome);
		await using var db = database.CreateContext();
		Assert.False(await db.Users.AnyAsync());
		Assert.False(await db.Roles.AnyAsync());
	}

	[Fact]
	public async Task WeakPassword_IsRejectedByIdentityPolicy_AndNoAdministratorExists()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);

		var outcome = await AdministratorBootstrap.RunAsync(host.Services, Settings("weak@example.test", "short"), NullLogger.Instance);
		Assert.Equal(AdministratorBootstrap.Outcome.IdentityRejected, outcome);
		Assert.Empty(await AdministratorEmailsAsync(host));
		await using var db = database.CreateContext();
		Assert.False(await db.Users.AnyAsync(u => u.Email == "weak@example.test"));
	}

	[Fact]
	public void BootstrapMode_HasNoHttpEndpoint()
	{
		// The bootstrap is selected only by a process argument; no controller or route exposes it.
		var controllers = typeof(Program).Assembly.GetTypes()
			.Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t));
		Assert.DoesNotContain(controllers, t => t.Name.Contains("Bootstrap", StringComparison.OrdinalIgnoreCase));
	}
}
