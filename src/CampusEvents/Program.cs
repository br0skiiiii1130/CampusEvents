using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
// Lesson 9 time policy: an approved Application:TimeZoneId is validated here at startup;
// when absent the host zone is used (docs/Production-Readiness.md: BLOCKED—POLICY UNDECIDED).
builder.Services.AddSingleton<TimeProvider>(serviceProvider => ApplicationTimeProvider.Create(
	serviceProvider.GetRequiredService<IConfiguration>()[ApplicationTimeProvider.ConfigurationKey],
	TimeProvider.System));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
	?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.User.RequireUniqueEmail = true;
	options.Password.RequiredLength = 8;
	options.Password.RequireDigit = true;
	options.Password.RequireLowercase = true;
	options.Password.RequireUppercase = true;
	options.Password.RequireNonAlphanumeric = false;
	options.SignIn.RequireConfirmedAccount = false;

	// Lesson 9 account policy: repeated failed passwords temporarily lock the account.
	// Lab values; the operator approves production thresholds (docs/Production-Readiness.md).
	options.Lockout.AllowedForNewUsers = true;
	options.Lockout.MaxFailedAccessAttempts = 5;
	options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
	options.LoginPath = "/Account/Login";
	options.AccessDeniedPath = "/Account/AccessDenied";
	options.Cookie.HttpOnly = true;
	options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
	options.Cookie.SameSite = SameSiteMode.Lax;
	options.ExpireTimeSpan = TimeSpan.FromHours(8);
	options.SlidingExpiration = true;
});

// Key-ring storage is a host decision (see docs/Production-Readiness.md); the application
// name keeps protected payloads compatible when the host persists and shares the key ring.
builder.Services.AddDataProtection().SetApplicationName("CampusEvents");

// Lesson 9: bounded request budget for the two public account-form POST endpoints.
// Lab defaults (5 per minute per path and address); optional overrides come from
// RateLimiting:AccountPost:PermitLimit and RateLimiting:AccountPost:WindowSeconds.
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

	options.AddPolicy("account-post", context =>
		RateLimitPartition.GetFixedWindowLimiter(
			partitionKey: $"{context.Request.Path.Value?.ToLowerInvariant()}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
			factory: _ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
					.GetValue("RateLimiting:AccountPost:PermitLimit", 5),
				Window = TimeSpan.FromSeconds(context.RequestServices.GetRequiredService<IConfiguration>()
					.GetValue("RateLimiting:AccountPost:WindowSeconds", 60)),
				QueueLimit = 0,
				AutoReplenishment = true
			}));

	options.OnRejected = async (context, cancellationToken) =>
	{
		var response = context.HttpContext.Response;
		response.StatusCode = StatusCodes.Status429TooManyRequests;
		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
		{
			response.Headers["Retry-After"] =
				Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
		}
		response.ContentType = "text/html; charset=utf-8";
		await response.WriteAsync(
			"<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Too many attempts</title></head>" +
			"<body><main><h1>Too many attempts</h1>" +
			"<p role=\"alert\">Too many attempts. Please try again later.</p>" +
			"<p><a href=\"/Events\">Return to Events</a></p></main></body></html>",
			cancellationToken);
	};
});

// Lesson 9: metadata-only HTTP request logging (no headers, query strings, cookies or bodies).
builder.Services.AddHttpLogging(options =>
{
	options.LoggingFields =
		HttpLoggingFields.RequestMethod |
		HttpLoggingFields.RequestPath |
		HttpLoggingFields.ResponseStatusCode |
		HttpLoggingFields.Duration;
	options.CombineLogs = true;
});

builder.Services.AddScoped<RegistrationService>();

var app = builder.Build();

// Resolve the clock once so an invalid configured time zone stops startup immediately.
_ = app.Services.GetRequiredService<TimeProvider>();

// Lesson 10: console-only first-Administrator bootstrap, started by an operator with
// --bootstrap-administrator. The web server is never started in this mode and no HTTP
// endpoint exists; the bootstrap refuses once any Administrator exists.
if (args.Contains(AdministratorBootstrap.Argument, StringComparer.Ordinal))
{
	var outcome = await AdministratorBootstrap.RunAsync(app.Services, app.Configuration, app.Logger);
	Environment.ExitCode = AdministratorBootstrap.ToExitCode(outcome);
	return;
}

app.UseHttpLogging();

if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Home/Error");
	app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();

if (app.Environment.IsDevelopment())
{
	using var scope = app.Services.CreateScope();
	var services = scope.ServiceProvider;
	var context = services.GetRequiredService<ApplicationDbContext>();
	await DbInitializer.SeedAsync(context, services.GetRequiredService<TimeProvider>());
	await IdentitySeedData.SeedAsync(services, builder.Configuration);
}

app.Run();

// Allows the existing integration-test project to host the real application.
public partial class Program { }
