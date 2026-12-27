using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/auth")]
[Tags("Auth")]
[AllowAnonymous]
public class AuthApiController(IApiAuthService authService) : ApiControllerBase
{
    [HttpPost("login")]
    [EndpointSummary("Log in")]
    [EndpointDescription("Returns a JWT. Send it with other requests as 'Authorization: Bearer <token>'.")]
    [ProducesResponseType<TokenDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenDto>> Login(LoginRequestDto request)
    {
        var result = await authService.LoginAsync(request);
        return result.Succeeded
            ? result.Value!
            : Problem(detail: result.Errors[0], statusCode: StatusCodes.Status401Unauthorized);
    }
}
