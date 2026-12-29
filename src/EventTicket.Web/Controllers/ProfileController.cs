using System.Security.Claims;
using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

[Authorize]
public class ProfileController(IProfileService profileService) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public Task<IActionResult> Index() => ShowProfileAsync();

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Prefix = "Form")] ProfileFormViewModel form)
    {
        if (ModelState.IsValid && Succeeded(await profileService.UpdateAsync(CurrentUserId, form)))
        {
            TempData["Success"] = "Your profile was saved.";
            return RedirectToAction(nameof(Index));
        }

        return await ShowProfileAsync();
    }

    /// <summary>The form is on the profile page. This URL is opened when a login was needed before saving it.</summary>
    [HttpGet]
    public IActionResult ChangePassword() => RedirectToAction(nameof(Index));

    [HttpPost]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordViewModel password)
    {
        if (ModelState.IsValid && Succeeded(await profileService.ChangePasswordAsync(CurrentUserId, password)))
        {
            TempData["Success"] = "Your password was changed.";
            return RedirectToAction(nameof(Index));
        }

        return await ShowProfileAsync();
    }

    /// <summary>After an error, the fields of the submitted form are filled from ModelState.</summary>
    private async Task<IActionResult> ShowProfileAsync()
    {
        var model = await profileService.GetProfileAsync(CurrentUserId);
        return model is null ? NotFound() : View(nameof(Index), model);
    }

    private bool Succeeded(OperationResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }

        return result.Succeeded;
    }
}
