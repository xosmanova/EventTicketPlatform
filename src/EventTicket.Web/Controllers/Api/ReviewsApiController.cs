using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/events/{id:int}/reviews")]
[Tags("Reviews")]
public class ReviewsApiController(IReviewService reviewService) : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [EndpointSummary("List the reviews of an event")]
    [EndpointDescription("Returns the average rating, the number of reviews for each rating and the reviews, the newest first.")]
    [ProducesResponseType<EventReviewsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventReviewsDto>> GetReviews(int id, [FromQuery] ReviewQueryDto query)
    {
        var reviews = await reviewService.GetForEventAsync(id, query.Page, query.PageSize);
        return reviews is null ? NotFound() : reviews.ToDto(query);
    }

    [HttpPost]
    [EndpointSummary("Review an event")]
    [EndpointDescription("For users who had a paid ticket, after the event has ended. A user can review an event once.")]
    [ProducesResponseType<ReviewDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Description = "The event does not exist or is not public.")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict,
        Description = "The user had no paid ticket, has already reviewed the event, or the event has not ended.")]
    public async Task<ActionResult<ReviewDto>> CreateReview(int id, CreateReviewDto request)
    {
        var result = await reviewService.CreateAsync(
            CurrentUserId, id, new ReviewFormViewModel { Rating = request.Rating, Comment = request.Comment });

        if (result.Succeeded)
        {
            return StatusCode(StatusCodes.Status201Created, result.Value!.ToDto());
        }

        return result.IsNotFound
            ? NotFound()
            : Problem(detail: result.Errors[0], statusCode: StatusCodes.Status409Conflict);
    }
}
