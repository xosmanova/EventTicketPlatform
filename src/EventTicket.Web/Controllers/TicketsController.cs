using System.Security.Claims;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

[Authorize]
public class TicketsController(ITicketService ticketService, ITicketPdfService ticketPdfService) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await ticketService.GetMyTicketsAsync(CurrentUserId));

    /// <summary>Downloads the tickets of one order.</summary>
    /// <param name="id">The order.</param>
    [HttpGet]
    public async Task<IActionResult> Pdf(int id)
    {
        var file = await ticketPdfService.GetForOrderAsync(CurrentUserId, id);
        return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName);
    }
}
