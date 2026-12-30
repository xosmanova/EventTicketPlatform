using System.Security.Claims;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace EventTicket.Web.Controllers;

/// <summary>Selecting and buying seats on the event page. The id is always the one of the event.</summary>
[Authorize]
public class SeatsController(ISeatService seatService, IOrderService orderService, IStringLocalizer<Texts> texts)
    : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    /// <summary>Called by seat-map.js. Returns all seats that the user now holds for the event.</summary>
    [HttpPost]
    public async Task<IActionResult> Hold(int id, int seatId)
    {
        var result = await seatService.HoldAsync(UserId, id, seatId);
        return result.Succeeded ? Ok(result.Value) : BadRequest(new { error = result.Errors[0] });
    }

    /// <summary>Called by seat-map.js, like <see cref="Hold"/>.</summary>
    [HttpPost]
    public async Task<IActionResult> Release(int id, int seatId) =>
        Ok(await seatService.ReleaseAsync(UserId, id, seatId));

    /// <summary>Called by discount.js to show the price before buying. Takes the same form fields as the purchase.</summary>
    [HttpPost]
    public async Task<IActionResult> Price(int id, [Bind(Prefix = "Purchase")] BuySeatsViewModel purchase)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new { error = FirstError() });
        }

        var result = await orderService.GetSeatPriceAsync(UserId, id, purchase.SeatIds, purchase.DiscountCode);
        return result.Succeeded ? Ok(result.Value) : BadRequest(new { error = result.Errors[0] });
    }

    /// <summary>The login page returns here when the login has expired before the purchase.</summary>
    [HttpGet]
    public IActionResult Buy(int id) => RedirectToAction("Details", "Events", new { id });

    [HttpPost]
    public async Task<IActionResult> Buy(int id, [Bind(Prefix = "Purchase")] BuySeatsViewModel purchase)
    {
        string error;
        if (ModelState.IsValid)
        {
            var result = await orderService.BuySeatsAsync(UserId, id, purchase.SeatIds, purchase.DiscountCode);
            if (result.Succeeded)
            {
                TempData["Success"] = texts["Your purchase is complete. Your tickets are below, and we also emailed them to you."].Value;
                return RedirectToAction("Index", "Tickets");
            }

            error = result.Errors[0];
        }
        else
        {
            error = FirstError();
        }

        // The page reads the seats again, so it shows the ones that are still held.
        TempData["Error"] = error;
        return RedirectToAction("Details", "Events", new { id });
    }

    private string FirstError() => ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
}
