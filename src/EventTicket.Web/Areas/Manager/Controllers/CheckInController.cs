using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class CheckInController(ICheckInService checkInService) : ManagerControllerBase
{
    [HttpGet]
    public Task<IActionResult> Index() => ShowPage(result: null);

    [HttpPost]
    public async Task<IActionResult> Index(string? code)
    {
        var result = string.IsNullOrWhiteSpace(code) ? null : await checkInService.CheckInAsync(ManagerId, code);

        // The page's script only needs the result; without JavaScript the whole page is returned.
        return Request.Headers.XRequestedWith == "XMLHttpRequest"
            ? PartialView("_CheckInResult", result)
            : await ShowPage(result);
    }

    private async Task<IActionResult> ShowPage(CheckInResultViewModel? result) =>
        View(new CheckInPageViewModel { Result = result, Events = await checkInService.GetEventsAsync(ManagerId) });
}
