using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/favorites")]
[Tags("Favorites")]
public class FavoritesApiController(IFavoriteService favoriteService) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("List my favorite events")]
    [EndpointDescription("Events that are not public at the moment, such as cancelled ones, are left out.")]
    [ProducesResponseType<FavoritesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FavoritesDto>> GetFavorites() =>
        (await favoriteService.GetFavoritesAsync(CurrentUserId)).ToDto();

    [HttpPost]
    [EndpointSummary("Add an event to my favorites")]
    [EndpointDescription("Also succeeds if the event is already a favorite.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Description = "The event does not exist or is not public.")]
    public async Task<IActionResult> AddFavorite(AddFavoriteDto request)
    {
        var result = await favoriteService.AddAsync(CurrentUserId, request.EventId);
        return result.Succeeded ? NoContent() : NotFound();
    }

    [HttpDelete("{eventId:int}")]
    [EndpointSummary("Remove an event from my favorites")]
    [EndpointDescription("Also succeeds if the event is not a favorite.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveFavorite(int eventId)
    {
        await favoriteService.RemoveAsync(CurrentUserId, eventId);
        return NoContent();
    }
}
