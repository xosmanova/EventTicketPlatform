using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Manager.Controllers;

[Area("Manager")]
[Authorize(Roles = RoleNames.Manager)]
public class HomeController : Controller
{
    public IActionResult Index() => View();
}
