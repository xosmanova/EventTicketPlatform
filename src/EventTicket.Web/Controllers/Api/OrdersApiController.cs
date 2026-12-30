using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/orders")]
[Tags("Orders")]
public class OrdersApiController(IOrderService orderService) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Buy tickets")]
    [EndpointDescription("Buys tickets of one type. The order is paid at once, because there is no real payment yet. "
        + "With a discount code, the order fails if the code cannot be used. "
        + "Tickets for events with reserved seating can only be bought on the website.")]
    [ProducesResponseType<OrderConfirmationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Description = "The user has not confirmed their email address.")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Description = "The ticket type does not exist or is not on sale.")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Description = "Not enough tickets are left, the discount code cannot be used, or the event has reserved seating.")]
    public async Task<ActionResult<OrderConfirmationDto>> CreateOrder(CreateOrderDto request)
    {
        var result = await orderService.BuyTicketsAsync(
            CurrentUserId, request.EventId, request.TicketTypeId, request.Quantity, request.DiscountCode);

        if (result.Succeeded)
        {
            return StatusCode(StatusCodes.Status201Created, result.Value);
        }

        return Problem(
            detail: result.Errors[0],
            statusCode: result switch
            {
                { IsForbidden: true } => StatusCodes.Status403Forbidden,
                { IsNotFound: true } => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status409Conflict
            });
    }
}
