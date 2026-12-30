using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class SeatingController(IEventSeatingService seatingService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(int eventId)
    {
        var model = await seatingService.GetAsync(ManagerId, eventId);
        return model is null ? NotFound() : View(model);
    }

    /// <param name="rows">The ticket type of every row, by the id of the row.</param>
    [HttpPost]
    public async Task<IActionResult> Index(int eventId, [FromForm(Name = "rows")] Dictionary<int, int?> rows)
    {
        var result = ModelState.IsValid ? await seatingService.AssignAsync(ManagerId, eventId, rows) : null;
        if (result is null)
        {
            return BadRequest();
        }

        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The rows were saved."]);
        return RedirectToAction(nameof(Index), new { eventId });
    }
}
