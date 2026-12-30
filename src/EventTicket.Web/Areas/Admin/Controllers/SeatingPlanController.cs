using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

/// <summary>The id in the address is always the one of the venue.</summary>
public class SeatingPlanController(ISeatingPlanService seatingPlanService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(int id)
    {
        var model = await seatingPlanService.GetAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public Task<IActionResult> AddSection(int id, [Bind(Prefix = "NewSection")] SeatSectionFormViewModel form) =>
        SaveAsync(id, () => seatingPlanService.AddSectionAsync(id, form));

    [HttpPost]
    public Task<IActionResult> RenameSection(int id, int sectionId, SeatSectionNameViewModel form) =>
        SaveAsync(id, () => seatingPlanService.RenameSectionAsync(id, sectionId, form.Name));

    [HttpPost]
    public Task<IActionResult> DeleteSection(int id, int sectionId) =>
        SaveAsync(id, () => seatingPlanService.DeleteSectionAsync(id, sectionId));

    [HttpPost]
    public Task<IActionResult> AddRow(int id, int sectionId, SeatRowFormViewModel form) =>
        SaveAsync(id, () => seatingPlanService.AddRowAsync(id, sectionId, form));

    [HttpPost]
    public Task<IActionResult> UpdateRow(int id, int rowId, SeatRowFormViewModel form) =>
        SaveAsync(id, () => seatingPlanService.UpdateRowAsync(id, rowId, form));

    [HttpPost]
    public Task<IActionResult> DeleteRow(int id, int rowId) =>
        SaveAsync(id, () => seatingPlanService.DeleteRowAsync(id, rowId));

    /// <summary>The page has many small forms, so errors are shown at the top after a redirect.</summary>
    private async Task<IActionResult> SaveAsync(int id, Func<Task<OperationResult>> save)
    {
        var result = ModelState.IsValid
            ? await save()
            : OperationResult.Failure([.. ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)]);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The seating plan was saved."]);
        return RedirectToAction(nameof(Index), new { id });
    }
}
