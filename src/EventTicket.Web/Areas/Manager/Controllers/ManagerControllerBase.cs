using System.Security.Claims;
using EventTicket.Application.Common;
using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

[Area("Manager")]
[Authorize(Roles = RoleNames.Manager)]
public abstract class ManagerControllerBase : Controller
{
    /// <summary>Passed to every service call, so the services only return this manager's own data.</summary>
    protected string ManagerId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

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
}
