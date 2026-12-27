using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/tickets")]
[Tags("Tickets")]
public class TicketsApiController(ITicketService ticketService) : ApiControllerBase
{
    [HttpGet("my")]
    [EndpointSummary("List my tickets")]
    [ProducesResponseType<MyTicketsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MyTicketsDto>> GetMyTickets() =>
        (await ticketService.GetMyTicketsAsync(CurrentUserId)).ToDto();
}
