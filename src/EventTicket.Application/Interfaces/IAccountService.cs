using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IAccountService
{
    /// <summary>Creates an account with the User role and signs it in.</summary>
    Task<OperationResult> RegisterAsync(RegisterViewModel model);

    Task<OperationResult> LoginAsync(LoginViewModel model);

    Task LogoutAsync();
}
