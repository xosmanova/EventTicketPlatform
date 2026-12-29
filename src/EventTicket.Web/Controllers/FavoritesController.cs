using System.Security.Claims;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers;

[Authorize]
public class FavoritesController(IFavoriteService favoriteService) : Controller
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await favoriteService.GetFavoritesAsync(CurrentUserId));

    /// <summary>Called by favorites.js. The new state is sent, not toggled, so a repeated request changes nothing.</summary>
    [HttpPost]
    public async Task<IActionResult> Set(int id, bool isFavorite)
    {
        if (!isFavorite)
        {
            await favoriteService.RemoveAsync(CurrentUserId, id);
            return NoContent();
        }

        var result = await favoriteService.AddAsync(CurrentUserId, id);
        return result.Succeeded ? NoContent() : NotFound();
    }
}
