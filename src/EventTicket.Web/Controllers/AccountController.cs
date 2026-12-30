using System.Security.Claims;
using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Web.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace EventTicket.Web.Controllers;

public class AccountController(IAccountService accountService, IStringLocalizer<Texts> texts) : Controller
{
    [HttpGet]
    public IActionResult Register(string? returnUrl = null) => ShowForm(new RegisterViewModel(), returnUrl);

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        if (ModelState.IsValid && Succeeded(await accountService.RegisterAsync(model)))
        {
            TempData["Success"] = texts["Your account was created. We sent you an email with a link to confirm your address. You can buy tickets after that."].Value;
            return RedirectToLocal(returnUrl);
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) => ShowForm(new LoginViewModel(), returnUrl);

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (ModelState.IsValid)
        {
            var result = await accountService.LoginAsync(model);
            if (Succeeded(result))
            {
                HttpContext.SetLanguage(result.Value!);
                return RedirectToLocal(returnUrl);
            }
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await accountService.LogoutAsync();
        return RedirectToAction("Index", "Home");
    }

    /// <summary>The link in the confirmation email. It also works in a browser without a login.</summary>
    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token) =>
        View(await accountService.ConfirmEmailAsync(userId ?? string.Empty, token ?? string.Empty));

    /// <summary>The button is on the profile page. This URL is opened when a login was needed before sending.</summary>
    [HttpGet]
    [Authorize]
    public IActionResult ResendConfirmation() => RedirectToAction("Index", "Profile");

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> ResendConfirmation(string? returnUrl)
    {
        var result = await accountService.ResendConfirmationAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.Succeeded)
        {
            TempData["Success"] = texts["We sent you a new confirmation email."].Value;
        }
        else
        {
            TempData["Error"] = result.Errors[0];
        }

        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Profile");
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await accountService.SendPasswordResetAsync(model);

        // The same answer whether or not the account exists, so nobody can find out who has one.
        return View("ForgotPasswordSent");
    }

    /// <summary>The link in the password email.</summary>
    [HttpGet]
    public IActionResult ResetPassword(string? userId, string? token) =>
        View(new ResetPasswordViewModel { UserId = userId ?? string.Empty, Token = token ?? string.Empty });

    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (ModelState.IsValid && Succeeded(await accountService.ResetPasswordAsync(model)))
        {
            TempData["Success"] = texts["Your password was changed. You can log in with it now."].Value;
            return RedirectToAction(nameof(Login));
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult ShowForm(object model, string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    private bool Succeeded(OperationResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }

        return result.Succeeded;
    }

    // Only local URLs are followed, so a crafted link cannot send users to another site.
    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home");
}
