using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class ReviewsController(IManagerReviewService reviewService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(int? eventId, int pageNumber = 1) =>
        View(await reviewService.GetReviewsAsync(ManagerId, eventId, pageNumber));

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? reply, int? eventId, int pageNumber = 1)
    {
        var result = await reviewService.ReplyAsync(ManagerId, id, reply);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["Your reply was saved."]);
        return RedirectToAction(nameof(Index), new { eventId, pageNumber });
    }
}
