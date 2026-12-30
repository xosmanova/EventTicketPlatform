using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Areas.Admin.Controllers;

public class UsersController(IAdminUserService userService) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int pageNumber = 1)
    {
        ViewData["Search"] = search;
        ViewData["CurrentUserId"] = CurrentUserId;
        return View(await userService.GetUsersAsync(search, pageNumber));
    }

    [HttpPost]
    public async Task<IActionResult> ChangeRole(string id, string? role, string? search) =>
        ShowResult(await userService.ChangeRoleAsync(CurrentUserId, id, role), L["The role was changed."], search);

    [HttpPost]
    public async Task<IActionResult> Lock(string id, string? search) =>
        ShowResult(await userService.LockAsync(CurrentUserId, id), L["The account was locked."], search);

    [HttpPost]
    public async Task<IActionResult> Unlock(string id, string? search) =>
        ShowResult(await userService.UnlockAsync(id), L["The account was unlocked."], search);

    private IActionResult ShowResult(OperationResult result, string successMessage, string? search)
    {
        if (result.IsNotFound)
        {
            return NotFound();
        }

        SetMessage(result, successMessage);
        return RedirectToAction(nameof(Index), new { search });
    }
}
