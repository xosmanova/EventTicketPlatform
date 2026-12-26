using System.Security.Claims;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

public class EventsController(IEventService eventService, IOrderService orderService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(EventFilterViewModel filter)
    {
        return View(await eventService.SearchAsync(filter));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await eventService.GetDetailsAsync(id);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>Buys tickets. Shares its URL with the page, so logging in returns the user to the event.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Details(int id, [Bind(Prefix = "Purchase")] BuyTicketsViewModel purchase)
    {
        if (ModelState.IsValid)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var result = await orderService.BuyTicketsAsync(userId, id, purchase.TicketTypeId!.Value, purchase.Quantity);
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

        var model = await eventService.GetDetailsAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        model.Purchase = purchase;
        return View(model);
    }
}
