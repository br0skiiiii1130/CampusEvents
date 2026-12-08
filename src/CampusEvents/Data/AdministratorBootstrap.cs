using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Data;

/// <summary>
/// Lesson 10 production bootstrap for the FIRST Administrator.
///
/// Runs only when an operator starts the published app with the
/// <c>--bootstrap-administrator</c> argument from their own terminal; the web server is
/// never started in that mode and there is no HTTP endpoint. Credentials come from
/// process environment variables (<c>BootstrapAdministrator__Email</c>,
/// <c>BootstrapAdministrator__Password</c>), never from committed files or the web host.
/// It refuses to run once any Administrator exists, so it cannot be used to add or take
/// over privileged accounts later; further role changes go through the audited Admin UI.
/// </summary>
public static class AdministratorBootstrap
{
	public const string Argument = "--bootstrap-administrator";

	public enum Outcome
	{
		// Created and PromotedExistingAccount are successes (process exit code 0).
		Created = 0,
		PromotedExistingAccount = 1,
		MissingConfiguration = 2,
		AdministratorAlreadyExists = 3,
		IdentityRejected = 4
	}

	public static int ToExitCode(Outcome outcome) =>
		outcome is Outcome.Created or Outcome.PromotedExistingAccount ? 0 : (int)outcome;

	public static async Task<Outcome> RunAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
	{
		var email = configuration["BootstrapAdministrator:Email"]?.Trim();
		var password = configuration["BootstrapAdministrator:Password"];
		var displayName = configuration["BootstrapAdministrator:DisplayName"]?.Trim();

		if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
		{
			logger.LogError("Administrator bootstrap refused: BootstrapAdministrator:Email and BootstrapAdministrator:Password must be supplied through the operator's environment.");
			return Outcome.MissingConfiguration;
		}

		using var scope = services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

		foreach (var roleName in new[] { RoleNames.Administrator, RoleNames.Organizer })
		{
			if (!await roles.RoleExistsAsync(roleName))
			{
				var created = await roles.CreateAsync(new IdentityRole(roleName));
				if (!created.Succeeded)
				{
					logger.LogError("Administrator bootstrap failed while creating role {Role}.", roleName);
					return Outcome.IdentityRejected;
				}
			}
		}

		if ((await users.GetUsersInRoleAsync(RoleNames.Administrator)).Count > 0)
		{
			logger.LogError("Administrator bootstrap refused: an Administrator already exists. Use the audited Admin workflow instead.");
			return Outcome.AdministratorAlreadyExists;
		}

		var user = await users.FindByEmailAsync(email);
		var outcome = Outcome.PromotedExistingAccount;
		if (user is null)
		{
			user = new ApplicationUser
			{
				UserName = email,
				Email = email,
				DisplayName = string.IsNullOrWhiteSpace(displayName) ? "CEMS Administrator" : displayName
			};
			var created = await users.CreateAsync(user, password);
			if (!created.Succeeded)
			{
				// Identity's own messages (e.g. password policy) contain no secret values.
				logger.LogError("Administrator bootstrap refused by Identity: {Errors}",
					string.Join("; ", created.Errors.Select(error => error.Code)));
				return Outcome.IdentityRejected;
			}
			outcome = Outcome.Created;
		}

		var assigned = await users.AddToRoleAsync(user, RoleNames.Administrator);
		if (!assigned.Succeeded)
		{
			logger.LogError("Administrator bootstrap could not assign the Administrator role.");
			return Outcome.IdentityRejected;
		}

		// Log the stable user id only; never the email or password.
		logger.LogWarning("Security action {Action} by {ActorUserId} on User/{TargetId}: {Outcome}",
			"AdministratorBootstrap", "operator-console", user.Id, outcome.ToString());
		return outcome;
	}
}
