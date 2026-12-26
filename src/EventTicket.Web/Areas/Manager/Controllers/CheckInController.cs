using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class CheckInController(ICheckInService checkInService) : ManagerControllerBase
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Index(string? code)
    {
        var result = string.IsNullOrWhiteSpace(code) ? null : await checkInService.CheckInAsync(ManagerId, code);

        // The page's script only needs the result; without JavaScript the whole page is returned.
        return Request.Headers.XRequestedWith == "XMLHttpRequest"
            ? PartialView("_CheckInResult", result)
            : View(result);
    }
}
