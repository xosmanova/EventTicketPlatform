using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class OrdersController(IAdminOrderService orderService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(OrderFilterViewModel filter)
    {
        ViewData["Filter"] = filter;
        return View(await orderService.GetOrdersAsync(filter));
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

        SetMessage(result, "The order was refunded and its tickets are no longer valid.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
