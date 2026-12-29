using System.Security.Claims;
using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

/// <summary>The user's own review of an event. The id is always the id of the event.</summary>
[Authorize]
public class ReviewsController(IReviewService reviewService) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var result = await reviewService.GetForEditAsync(CurrentUserId, id);
        return result.Succeeded ? View(result.Value) : ToEvent(result, id, "");
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] ReviewFormViewModel form)
    {
        var current = await reviewService.GetForEditAsync(CurrentUserId, id);
        if (!current.Succeeded)
        {
            return ToEvent(current, id, "");
        }

        var model = current.Value!;
        if (!ModelState.IsValid)
        {
            model.Form = form;
            return View(model);
        }

        OperationResult result = model.HasReview
            ? await reviewService.UpdateAsync(CurrentUserId, id, form)
            : await reviewService.CreateAsync(CurrentUserId, id, form);

        return ToEvent(result, id, "Your review was saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id) =>
        ToEvent(await reviewService.DeleteAsync(CurrentUserId, id), id, "Your review was deleted.");

    /// <summary>Goes back to the event page and shows the outcome there.</summary>
    private IActionResult ToEvent(OperationResult result, int eventId, string successMessage)
    {
        if (result.IsNotFound)
        {
            return NotFound();
        }

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? successMessage : result.Errors[0];
        return RedirectToAction("Details", "Events", new { id = eventId });
    }
}
