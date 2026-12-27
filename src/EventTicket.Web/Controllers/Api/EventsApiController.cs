using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/events")]
[Tags("Events")]
[AllowAnonymous]
public class EventsApiController(IEventService eventService) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("List upcoming events")]
    [EndpointDescription("Returns approved events that have not started yet, the next one first.")]
    [ProducesResponseType<PagedDto<EventSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedDto<EventSummaryDto>>> GetEvents([FromQuery] EventQueryDto query)
    {
        var filter = new EventFilterViewModel
        {
            Search = query.Search,
            CategoryId = query.CategoryId,
            City = query.City,
            Date = query.Date,
            PageNumber = query.Page
        };

        return (await eventService.GetPageAsync(filter, query.PageSize)).ToDto(query);
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("Get an event")]
    [EndpointDescription("Returns an approved event with its ticket types. Also works for past events.")]
    [ProducesResponseType<EventDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDetailsDto>> GetEvent(int id)
    {
        var ev = await eventService.GetDetailsAsync(id);
        return ev is null ? NotFound() : ev.ToDto();
    }
}
