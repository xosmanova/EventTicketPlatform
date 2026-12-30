using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class OrdersController(IAdminOrderService orderService, IExportService exportService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(OrderFilterViewModel filter)
    {
        ViewData["Filter"] = filter;
        return View(await orderService.GetOrdersAsync(filter));
    }

    /// <summary>Takes the same filter as the list.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(OrderFilterViewModel filter, ExportFormat format)
    {
        var file = await exportService.ExportOrdersAsync(filter, format);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await orderService.GetDetailsAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Refund(int id)
    {
        var result = await orderService.RefundAsync(id);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, L["The order was refunded and its tickets are no longer valid."]);
        return RedirectToAction(nameof(Details), new { id });
    }
}
