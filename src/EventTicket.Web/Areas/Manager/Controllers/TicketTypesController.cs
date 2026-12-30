using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class TicketTypesController(IManagerTicketTypeService ticketTypeService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(int eventId)
    {
        var model = await ticketTypeService.GetForEventAsync(ManagerId, eventId);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(int eventId, [Bind(Prefix = "NewType")] TicketTypeFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await ticketTypeService.CreateAsync(ManagerId, eventId, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The ticket type was added."].Value;
                return RedirectToAction(nameof(Index), new { eventId });
            }

            AddErrors(result);
        }

        var model = await ticketTypeService.GetForEventAsync(ManagerId, eventId);
        if (model is null)
        {
            return NotFound();
        }

        model.NewType = form;
        return View(nameof(Index), model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await ticketTypeService.GetForEditAsync(ManagerId, id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] TicketTypeFormViewModel form)
    {
        var model = await ticketTypeService.GetForEditAsync(ManagerId, id);
        if (model is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var result = await ticketTypeService.UpdateAsync(ManagerId, id, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The ticket type was saved."].Value;
                return RedirectToAction(nameof(Index), new { eventId = model.EventId });
            }

            AddErrors(result);
        }

        model.Form = form;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, int eventId)
    {
        var result = await ticketTypeService.DeleteAsync(ManagerId, id);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The ticket type was deleted."]);
        return RedirectToAction(nameof(Index), new { eventId });
    }
}
