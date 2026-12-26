using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

[Area("Manager")]
[Authorize(Roles = RoleNames.Manager)]
public abstract class ManagerControllerBase : PanelControllerBase
{
    /// <summary>Passed to every service call, so the services only return this manager's own data.</summary>
    protected string ManagerId => CurrentUserId;
}
