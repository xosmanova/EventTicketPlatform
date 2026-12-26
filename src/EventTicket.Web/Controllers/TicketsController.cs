using System.Security.Claims;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

[Authorize]
public class TicketsController(ITicketService ticketService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(await ticketService.GetMyTicketsAsync(userId));
    }
}
