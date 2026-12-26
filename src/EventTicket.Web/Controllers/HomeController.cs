using System.Diagnostics;
using EventTicket.Application.Interfaces;
using EventTicket.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

public class HomeController(IEventService eventService) : Controller
{
    private const int UpcomingEventCount = 6;

    public async Task<IActionResult> Index()
    {
        return View(await eventService.GetUpcomingAsync(UpcomingEventCount));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // Error pages are re-executed with the original HTTP method, so they must accept any request.
    [IgnoreAntiforgeryToken]
    public IActionResult HttpStatus(int code)
    {
        return View(code);
    }

    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
