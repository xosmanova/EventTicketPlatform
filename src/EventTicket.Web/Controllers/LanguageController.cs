using System.Security.Claims;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Web.Localization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

public class LanguageController(IProfileService profileService) : Controller
{
    /// <summary>Called by the language switcher. Users who are logged in also get their emails in this language.</summary>
    [HttpPost]
    public async Task<IActionResult> Set(string? language, string? returnUrl)
    {
        if (language is null || !Languages.All.Contains(language))
        {
            return BadRequest();
        }

        HttpContext.SetLanguage(language);
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
        {
            await profileService.SetLanguageAsync(userId, language);
        }

        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home");
    }
}
