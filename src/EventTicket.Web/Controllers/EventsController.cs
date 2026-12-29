using System.Security.Claims;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

public class EventsController(IEventService eventService, IOrderService orderService) : Controller
{
    /// <summary>Null for anonymous visitors.</summary>
    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<IActionResult> Index(EventFilterViewModel filter)
    {
        return View(await eventService.SearchAsync(filter, CurrentUserId));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await eventService.GetDetailsAsync(id, CurrentUserId);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>Buys tickets. Shares its URL with the page, so logging in returns the user to the event.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Details(int id, [Bind(Prefix = "Purchase")] BuyTicketsViewModel purchase)
    {
        if (ModelState.IsValid)
        {
            var result = await orderService.BuyTicketsAsync(CurrentUserId!, id, purchase.TicketTypeId!.Value, purchase.Quantity);
            if (result.Succeeded)
            {
                TempData["Success"] = "Your purchase is complete. Your tickets are below.";
                return RedirectToAction("Index", "Tickets");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }
        }

        var model = await eventService.GetDetailsAsync(id, CurrentUserId);
        if (model is null)
        {
            return NotFound();
        }

        model.Purchase = purchase;
        return View(model);
    }
}
