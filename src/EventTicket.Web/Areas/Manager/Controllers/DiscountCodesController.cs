using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

public class DiscountCodesController(IDiscountCodeService discountCodeService) : ManagerControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(int eventId)
    {
        var model = await discountCodeService.GetForEventAsync(ManagerId, eventId);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int eventId)
    {
        var model = await discountCodeService.GetNewAsync(ManagerId, eventId);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(int eventId, [Bind(Prefix = "Form")] DiscountCodeFormViewModel form)
    {
        var model = await discountCodeService.GetNewAsync(ManagerId, eventId);
        if (model is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var result = await discountCodeService.CreateAsync(ManagerId, eventId, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The discount code was added."].Value;
                return RedirectToAction(nameof(Index), new { eventId });
            }

            AddErrors(result);
        }

        model.Form = form;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await discountCodeService.GetForEditAsync(ManagerId, id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] DiscountCodeFormViewModel form)
    {
        var model = await discountCodeService.GetForEditAsync(ManagerId, id);
        if (model is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var result = await discountCodeService.UpdateAsync(ManagerId, id, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The discount code was saved."].Value;
                return RedirectToAction(nameof(Index), new { eventId = model.EventId });
            }

            AddErrors(result);
        }

        model.Form = form;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> SetActive(int id, int eventId, bool isActive)
    {
        var result = await discountCodeService.SetActiveAsync(ManagerId, id, isActive);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, isActive ? L["The discount code was activated."] : L["The discount code was deactivated."]);
        return RedirectToAction(nameof(Index), new { eventId });
    }
}
