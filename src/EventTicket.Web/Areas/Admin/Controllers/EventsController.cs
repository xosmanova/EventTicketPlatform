using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class EventsController(
    IAdminEventService eventService,
    IEventCancellationService cancellationService,
    IExportService exportService)
    : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Pending(int pageNumber = 1) => View(await eventService.GetPendingAsync(pageNumber));

    [HttpGet]
    public async Task<IActionResult> Index(EventStatus? status, int pageNumber = 1)
    {
        ViewData["Status"] = status;
        return View(await eventService.GetEventsAsync(status, pageNumber));
    }

    /// <summary>Takes the same filter as the list.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(EventStatus? status, ExportFormat format)
    {
        var file = await exportService.ExportEventsAsync(status, format);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await eventService.GetDetailsAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id)
    {
        var result = await eventService.ApproveAsync(id);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The event was approved and is now on the public site."]);
        return RedirectToAction(nameof(Pending));
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        var result = await eventService.RejectAsync(id, reason);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The event was rejected. The manager can see the reason."]);
        return RedirectToAction(nameof(Pending));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await cancellationService.CancelAsync(id, managerId: null);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, CancelledMessage(result.Value));
        return RedirectToAction(nameof(Details), new { id });
    }
}
