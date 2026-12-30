using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class CategoriesController(ICategoryService categoryService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await categoryService.GetAllAsync());

    [HttpGet]
    public IActionResult Create() => View(new CategoryFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CategoryFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await categoryService.CreateAsync(form);
            if (result.Succeeded)
            {
                TempData["Success"] = L["The category was added."].Value;
                return RedirectToAction(nameof(Index));
            }

            AddErrors(result);
        }

        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var form = await categoryService.GetForEditAsync(id);
        return form is null ? NotFound() : View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            var result = await categoryService.UpdateAsync(id, form);
            if (result.IsNotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                TempData["Success"] = L["The category was saved."].Value;
                return RedirectToAction(nameof(Index));
            }

            AddErrors(result);
        }

        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await categoryService.DeleteAsync(id);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The category was deleted."]);
        return RedirectToAction(nameof(Index));
    }
}
