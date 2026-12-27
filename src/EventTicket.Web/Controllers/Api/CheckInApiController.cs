using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/checkin")]
[Tags("Check-in")]
[Authorize(Roles = RoleNames.Manager)]
public class CheckInApiController(ICheckInService checkInService) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Check in a ticket")]
    [EndpointDescription("Managers only. Errors have a 'reason' field: NotFound, OtherManagersEvent, EventCancelled, NotPaid or AlreadyUsed.")]
    [ProducesResponseType<CheckedInTicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Description = "Not a manager, or the ticket is for another manager's event.")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Description = "The code does not exist.")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Description = "The ticket is already used, not paid, or its event was cancelled.")]
    public async Task<ActionResult<CheckedInTicketDto>> CheckIn(CheckInRequestDto request)
    {
        var result = await checkInService.CheckInAsync(CurrentUserId, request.Code);
        var ticket = result.ToDto();

        return result.Status switch
        {
            CheckInStatus.CheckedIn => Ok(ticket),
            CheckInStatus.NotFound => Refuse(StatusCodes.Status404NotFound, "This ticket code does not exist."),
            CheckInStatus.OtherManagersEvent => Refuse(StatusCodes.Status403Forbidden, "This ticket is not for one of your events."),
            CheckInStatus.EventCancelled => Refuse(StatusCodes.Status409Conflict, "This event was cancelled."),
            CheckInStatus.NotPaid => Refuse(StatusCodes.Status409Conflict, "This ticket's order is not paid."),
            _ => Refuse(StatusCodes.Status409Conflict, "This ticket has already been used.")
        };

        ObjectResult Refuse(int statusCode, string detail)
        {
            var extensions = new Dictionary<string, object?> { ["reason"] = result.Status.ToString() };
            if (ticket is not null)
            {
                extensions["ticket"] = ticket;
            }

            return Problem(detail: detail, statusCode: statusCode, extensions: extensions);
        }
    }
}
