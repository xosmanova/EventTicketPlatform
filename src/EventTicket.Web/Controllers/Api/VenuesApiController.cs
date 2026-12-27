using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/venues")]
[Tags("Venues")]
[AllowAnonymous]
public class VenuesApiController(IVenueService venueService) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("List venues")]
    [ProducesResponseType<IEnumerable<VenueDto>>(StatusCodes.Status200OK)]
    public async Task<IEnumerable<VenueDto>> GetVenues() =>
        (await venueService.GetAllAsync()).Select(v => v.ToDto());
}
