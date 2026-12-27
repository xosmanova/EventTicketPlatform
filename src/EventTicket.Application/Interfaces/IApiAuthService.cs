using EventTicket.Application.Common;
using EventTicket.Application.Dtos;

namespace EventTicket.Application.Interfaces;

public interface IApiAuthService
{
    /// <summary>Checks the password and returns a JWT. Does not create a cookie.</summary>
    Task<OperationResult<TokenDto>> LoginAsync(LoginRequestDto request);
}
