using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class VenuesController(IVenueService venueService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await venueService.GetAllAsync());

    [HttpGet]
    public IActionResult Create() => View(new VenueFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(VenueFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await venueService.CreateAsync(form);
            if (result.Succeeded)
            {
                TempData["Success"] = L["The venue was added."].Value;
                return RedirectToAction(nameof(Index));
            }

            AddErrors(result);
        }

        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var form = await venueService.GetForEditAsync(id);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, VenueFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await venueService.UpdateAsync(id, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The venue was saved."].Value;
                return RedirectToAction(nameof(Index));
            }

            AddErrors(result);
        }

        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await venueService.DeleteAsync(id);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The venue was deleted."]);
        return RedirectToAction(nameof(Index));
    }
}
