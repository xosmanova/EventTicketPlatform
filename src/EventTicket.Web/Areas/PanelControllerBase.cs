using System.Security.Claims;
using EventTicket.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas;

/// <summary>Helpers shared by the Manager and Admin panels.</summary>
public abstract class PanelControllerBase : Controller
{
    protected string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    protected void AddErrors(OperationResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }
    }

    /// <summary>Stores the outcome so the next page can show it after a redirect.</summary>
    protected void SetMessage(OperationResult result, string successMessage)
    {
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? successMessage : string.Join(" ", result.Errors);
    }

    protected static string CancelledMessage(int refundedOrders) => refundedOrders switch
    {
        0 => "The event was cancelled. It had no paid orders.",
        1 => "The event was cancelled and 1 order was refunded.",
        _ => $"The event was cancelled and {refundedOrders} orders were refunded."
    };
}
