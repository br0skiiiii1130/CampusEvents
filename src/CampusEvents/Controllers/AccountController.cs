using CampusEvents.Models;
using CampusEvents.Services;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusEvents.Controllers;

public class AccountController : Controller
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly SignInManager<ApplicationUser> _signInManager;
	private readonly ILogger<AccountController> _logger;
	private readonly TimeProvider _timeProvider;

	public AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
		ILogger<AccountController> logger, TimeProvider timeProvider)
	{
		_userManager = userManager;
		_signInManager = signInManager;
		_logger = logger;
		_timeProvider = timeProvider;
	}

	[HttpGet]
	[AllowAnonymous]
	public IActionResult Register()
	{
		return View();
	}

	[HttpPost]
	[AllowAnonymous]
	[EnableRateLimiting("account-post")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Register(RegisterViewModel model)
	{
		if (!ModelState.IsValid)
		{
			return View(model);
		}

		var user = new ApplicationUser
		{
			UserName = model.Email,
			Email = model.Email,
			DisplayName = model.DisplayName
		};

		var result = await _userManager.CreateAsync(user, model.Password);

		if (result.Succeeded)
		{
			TempData["AccountNotice"] = "Account created. Sign in to continue.";
			return RedirectToAction("Index", "Events");
		}

		foreach (var error in result.Errors)
		{
			ModelState.AddModelError(string.Empty, error.Description);
		}

		return View(model);
	}

	[HttpGet]
	[AllowAnonymous]
	public IActionResult Login(string? returnUrl = null)
	{
		return View(new LoginViewModel
		{
			ReturnUrl = returnUrl
		});
	}

	[HttpPost]
	[AllowAnonymous]
	[EnableRateLimiting("account-post")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Login(LoginViewModel model)
	{
		if (!ModelState.IsValid)
		{
			return View(model);
		}

		// Lesson 9: failed passwords count toward the configured Identity lockout policy.
		var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, false, lockoutOnFailure: true);

		if (result.Succeeded)
		{
			if (Url.IsLocalUrl(model.ReturnUrl))
			{
				return LocalRedirect(model.ReturnUrl);
			}

			return RedirectToAction("Index", "Events");
		}

		// The submitted email and password are never logged; one generic message avoids account enumeration.
		SecurityEventLog.Write(_logger, _timeProvider, LogLevel.Warning,
			"Login", null, "Account", "unresolved",
			result.IsLockedOut ? "FailedLockedOut" : "Failed", HttpContext.TraceIdentifier);
		ModelState.AddModelError(string.Empty,
			"Invalid login attempt. Repeated failed attempts temporarily block sign-in.");

		return View(model);
	}

	[HttpPost]
	[Authorize]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Logout()
	{
		await _signInManager.SignOutAsync();

		return RedirectToAction("Index", "Events");
	}

	[HttpGet]
	[Authorize]
	public IActionResult AccessDenied()
	{
		Response.StatusCode = StatusCodes.Status403Forbidden;
		return View();
	}
}
