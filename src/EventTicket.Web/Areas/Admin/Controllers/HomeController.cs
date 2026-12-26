using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class HomeController(IAdminDashboardService dashboardService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await dashboardService.GetDashboardAsync());
}
