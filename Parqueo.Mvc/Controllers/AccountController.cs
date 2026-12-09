using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Parqueo.Security;

namespace Parqueo.Mvc.Controllers;

[Route("cuenta")]
public sealed class AccountController(
    SignInManager<IdentityUser> signInManager,
    UserManager<IdentityUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IConfiguration configuration,
    ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet("ingresar")]
    public IActionResult Login(string? returnUrl = null, string? error = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        ViewData["Error"] = error switch
        {
            "Google" => "No se pudo completar el inicio de sesión con Google.",
            "EmailNotVerified" => "La cuenta de Google debe tener un correo verificado.",
            "AccountUnavailable" => "Esta cuenta no puede iniciar sesión en este momento.",
            "Provisioning" => "No se pudo registrar el acceso. Inténtelo de nuevo más tarde.",
            _ => null
        };
        return View();
    }

    [AllowAnonymous]
    [HttpPost("google")]
    [ValidateAntiForgeryToken]
    public IActionResult Google(string? returnUrl = null)
    {
        var localReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
        var callbackUrl = Url.Action(
            nameof(GoogleCallback),
            "Account",
            new { returnUrl = localReturnUrl });
        var properties = signInManager.ConfigureExternalAuthenticationProperties(
            GoogleDefaults.AuthenticationScheme,
            callbackUrl!);
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    [AllowAnonymous]
    [HttpGet("google-callback")]
    public async Task<IActionResult> GoogleCallback(
        string? returnUrl = null,
        string? remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            logger.LogWarning("Google OAuth sign-in returned an error.");
            return RedirectToAction(nameof(Login), new { returnUrl, error = "Google" });
        }

        var loginInfo = await signInManager.GetExternalLoginInfoAsync();
        if (loginInfo is null)
        {
            logger.LogWarning("Google OAuth callback did not contain external login information.");
            return RedirectToAction(nameof(Login), new { returnUrl, error = "Google" });
        }

        var email = loginInfo.Principal.FindFirstValue(ClaimTypes.Email);
        var emailVerified = loginInfo.Principal.FindFirst("email_verified")?.Value;
        if (string.IsNullOrWhiteSpace(email) ||
            !bool.TryParse(emailVerified, out var isEmailVerified) ||
            !isEmailVerified)
        {
            return RedirectToAction(
                nameof(Login), new { returnUrl, error = "EmailNotVerified" });
        }

        var user = await userManager.FindByLoginAsync(
            loginInfo.LoginProvider, loginInfo.ProviderKey);
        if (user is null)
        {
            user = await userManager.FindByEmailAsync(email);
        }

        if (user is null)
        {
            user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };
            var createResult = await userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                logger.LogError(
                    "Could not create an Identity account for a verified Google user: {Errors}",
                    string.Join("; ", createResult.Errors.Select(error => error.Code)));
                return RedirectToAction(
                    nameof(Login), new { returnUrl, error = "Provisioning" });
            }
        }
        else if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                logger.LogError(
                    "Could not confirm the email of an Identity account: {Errors}",
                    string.Join("; ", updateResult.Errors.Select(error => error.Code)));
                return RedirectToAction(
                    nameof(Login), new { returnUrl, error = "Provisioning" });
            }
        }

        if (!await signInManager.CanSignInAsync(user))
        {
            logger.LogWarning("A Google user was denied because the local account is unavailable.");
            return RedirectToAction(
                nameof(Login), new { returnUrl, error = "AccountUnavailable" });
        }

        if (!await EnsureRolesExistAsync())
        {
            return RedirectToAction(
                nameof(Login), new { returnUrl, error = "Provisioning" });
        }

        var administratorEmails = configuration
            .GetSection("Authentication:Google:AdministratorEmails")
            .Get<string[]>() ?? [];
        var cashierEmails = configuration
            .GetSection("Authentication:Google:CashierEmails")
            .Get<string[]>() ?? [];
        var profile = ParqueoProfileResolver.Resolve(
            email, administratorEmails, cashierEmails);
        var existingRoles = await userManager.GetRolesAsync(user);
        if (existingRoles.Count != 1 ||
            !string.Equals(existingRoles[0], profile, StringComparison.Ordinal))
        {
            if (existingRoles.Count > 0)
            {
                var removeResult = await userManager.RemoveFromRolesAsync(user, existingRoles);
                if (!removeResult.Succeeded)
                {
                    logger.LogError(
                        "Could not update profile roles: {Errors}",
                        string.Join("; ", removeResult.Errors.Select(error => error.Code)));
                    return RedirectToAction(
                        nameof(Login), new { returnUrl, error = "Provisioning" });
                }
            }

            var roleResult = await userManager.AddToRoleAsync(user, profile);
            if (!roleResult.Succeeded)
            {
                logger.LogError(
                    "Could not assign the {Profile} profile: {Errors}",
                    profile,
                    string.Join("; ", roleResult.Errors.Select(error => error.Code)));
                return RedirectToAction(
                    nameof(Login), new { returnUrl, error = "Provisioning" });
            }
        }

        var userLogin = new UserLoginInfo(
            loginInfo.LoginProvider, loginInfo.ProviderKey, loginInfo.ProviderDisplayName);
        var existingLogin = await userManager.FindByLoginAsync(
            loginInfo.LoginProvider, loginInfo.ProviderKey);
        if (existingLogin is null)
        {
            var loginResult = await userManager.AddLoginAsync(user, userLogin);
            if (!loginResult.Succeeded)
            {
                logger.LogError(
                    "Could not link a verified Google login: {Errors}",
                    string.Join("; ", loginResult.Errors.Select(error => error.Code)));
                return RedirectToAction(
                    nameof(Login), new { returnUrl, error = "Provisioning" });
            }
        }

        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await signInManager.SignInAsync(user, isPersistent: false, loginInfo.LoginProvider);
        return RedirectToLocal(returnUrl);
    }

    [HttpPost("salir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet("denegado")]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private async Task<bool> EnsureRolesExistAsync()
    {
        foreach (var roleName in new[]
                 {
                     ParqueoRoles.ReadOnly,
                     ParqueoRoles.Cajero,
                     ParqueoRoles.Administrador
                 })
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (result.Succeeded ||
                await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            logger.LogError(
                "Could not create the {RoleName} role: {Errors}",
                roleName,
                string.Join("; ", result.Errors.Select(error => error.Code)));
            return false;
        }

        return true;
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction("Index", "Monitoreo");
}
