using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class ReviewsController(IAdminReviewService reviewService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(bool? isHidden, int pageNumber = 1)
    {
        ViewData["IsHidden"] = isHidden;
        return View(await reviewService.GetReviewsAsync(isHidden, pageNumber));
    }

    [HttpPost]
    public Task<IActionResult> Hide(int id, bool? isHidden, int pageNumber = 1) =>
        SetHiddenAsync(id, true, L["The review was hidden."], isHidden, pageNumber);

    [HttpPost]
    public Task<IActionResult> Unhide(int id, bool? isHidden, int pageNumber = 1) =>
        SetHiddenAsync(id, false, L["The review is visible again."], isHidden, pageNumber);

    /// <summary>The filter and page number are those of the list, so the admin returns to the same place.</summary>
    private async Task<IActionResult> SetHiddenAsync(int id, bool hide, string message, bool? isHidden, int pageNumber)
    {
        var result = await reviewService.SetHiddenAsync(id, hide);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, message);
        return RedirectToAction(nameof(Index), new { isHidden, pageNumber });
    }
}
