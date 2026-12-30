using System.Security.Claims;
using System.Text;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace EventTicket.Web.Controllers;

public class EventsController(
    IEventService eventService,
    IOrderService orderService,
    ISeatService seatService,
    IReviewService reviewService,
    ICalendarService calendarService,
    IAccountService accountService,
    AppUrls appUrls,
    IStringLocalizer<Texts> texts) : Controller
{
    private const int ReviewsPerPage = 10;

    /// <summary>Null for anonymous visitors.</summary>
    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<IActionResult> Index(EventFilterViewModel filter)
    {
        return View(await eventService.SearchAsync(filter, CurrentUserId));
    }

    /// <param name="pageNumber">The page of the reviews.</param>
    [HttpGet]
    public async Task<IActionResult> Details(int id, int pageNumber = 1)
    {
        var model = await GetPageAsync(id, pageNumber);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>Buys tickets. Shares its URL with the page, so logging in returns the user to the event.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Details(int id, [Bind(Prefix = "Purchase")] BuyTicketsViewModel purchase)
    {
        if (ModelState.IsValid)
        {
            var result = await orderService.BuyTicketsAsync(
                CurrentUserId!, id, purchase.TicketTypeId!.Value, purchase.Quantity, purchase.DiscountCode);
            if (result.Succeeded)
            {
                TempData["Success"] = texts["Your purchase is complete. Your tickets are below, and we also emailed them to you."].Value;
                return RedirectToAction("Index", "Tickets");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }
        }

        var model = await GetPageAsync(id, reviewsPage: 1);
        if (model is null)
        {
            return NotFound();
        }

        model.Purchase = purchase;
        return View(model);
    }

    /// <summary>Called by discount.js to show the price before buying. Takes the same form fields as the purchase.</summary>
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Price(int id, [Bind(Prefix = "Purchase")] BuyTicketsViewModel purchase)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new { error = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage });
        }

        var result = await orderService.GetPriceAsync(
            id, purchase.TicketTypeId!.Value, purchase.Quantity, purchase.DiscountCode);

        return result.Succeeded ? Ok(result.Value) : BadRequest(new { error = result.Errors[0] });
    }

    /// <summary>Downloads the event as a calendar file.</summary>
    [HttpGet]
    public async Task<IActionResult> Calendar(int id)
    {
        var eventUrl = appUrls.ToAbsolute(Url.Action(nameof(Details), new { id })!);
        var ics = await calendarService.GetIcsAsync(id, User.FindFirstValue(ClaimTypes.NameIdentifier), eventUrl);
        return ics is null
            ? NotFound()
            : File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"event-{id}.ics");
    }

    private async Task<EventDetailsViewModel?> GetPageAsync(int id, int reviewsPage)
    {
        var model = await eventService.GetDetailsAsync(id, CurrentUserId);
        if (model is not null)
        {
            model.MustConfirmEmail = CurrentUserId is { } userId && !await accountService.IsEmailConfirmedAsync(userId);
            model.SeatMap = model.HasReservedSeating ? await seatService.GetMapAsync(id, CurrentUserId) : null;
            model.Reviews = await reviewService.GetForEventAsync(id, reviewsPage, ReviewsPerPage, CurrentUserId);
        }

        return model;
    }
}
