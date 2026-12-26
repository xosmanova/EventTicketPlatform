using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class HomeController(IManagerEventService eventService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await eventService.GetDashboardAsync(ManagerId));
}
