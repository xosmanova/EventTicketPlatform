using EventTicket.Application.Common;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class EventsController(
    IManagerEventService eventService,
    IEventCancellationService cancellationService,
    ISalesService salesService,
    IExportService exportService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await eventService.GetEventsAsync(ManagerId));

    [HttpGet]
    public Task<IActionResult> Create() => ShowForm(NewEvent(new EventFormViewModel()));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] EventFormViewModel form, IFormFile? image)
    {
        if (ModelState.IsValid)
        {
            await using var stream = image?.OpenReadStream();
            var result = await eventService.CreateAsync(ManagerId, form, ToUpload(image, stream));
            if (result.Succeeded)
            {
                TempData["Success"] = L["The event was created and is waiting for approval. Now add its ticket types."].Value;
                return RedirectToAction("Index", "TicketTypes", new { eventId = result.Value });
            }

            AddErrors(result);
        }

        return await ShowForm(NewEvent(form));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await eventService.GetForEditAsync(ManagerId, id);
        if (model is null)
        {
            return NotFound();
        }

        if (!model.CanEdit)
        {
            TempData["Error"] = L["Cancelled events and events that have already started cannot be changed."].Value;
            return RedirectToAction(nameof(Index));
        }

        return await ShowForm(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] EventFormViewModel form, IFormFile? image)
    {
        if (ModelState.IsValid)
        {
            await using var stream = image?.OpenReadStream();
            var result = await eventService.UpdateAsync(ManagerId, id, form, ToUpload(image, stream));
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The changes were saved. The event is waiting for approval."].Value;
                return RedirectToAction(nameof(Index));
            }

            AddErrors(result);
        }

        var model = await eventService.GetForEditAsync(ManagerId, id);
        if (model is null)
        {
            return NotFound();
        }

        model.Form = form;
        return await ShowForm(model);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await cancellationService.CancelAsync(id, ManagerId);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, CancelledMessage(result.Value));
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Sales(int id, int pageNumber = 1)
    {
        var model = await salesService.GetEventSalesAsync(ManagerId, id, pageNumber);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ExportAttendees(int id, ExportFormat format)
    {
        var file = await exportService.ExportAttendeesAsync(ManagerId, id, format);
        return file is null ? NotFound() : File(file.Content, file.ContentType, file.FileName);
    }

    private async Task<IActionResult> ShowForm(EventEditViewModel model)
    {
        model.Options = await eventService.GetFormOptionsAsync();
        return View(model);
    }

    private static EventEditViewModel NewEvent(EventFormViewModel form) => new() { Form = form, CanEdit = true };

    private static FileUpload? ToUpload(IFormFile? file, Stream? stream) =>
        file is null || stream is null ? null : new FileUpload(stream, file.Length);
}
