using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IAccountService
{
    /// <summary>Creates an account with the User role and the current language, signs it in and emails a confirmation link.</summary>
    Task<OperationResult> RegisterAsync(RegisterViewModel model);

    /// <summary>Returns the language that the user has chosen.</summary>
    Task<OperationResult<string>> LoginAsync(LoginViewModel model);

    Task LogoutAsync();

    Task<bool> IsEmailConfirmedAsync(string userId);

    /// <summary>Emails a new confirmation link, at most once a minute.</summary>
    Task<OperationResult> ResendConfirmationAsync(string userId);

    Task<OperationResult> ConfirmEmailAsync(string userId, string token);

    /// <summary>Emails a link to choose a new password, at most once a minute. Does nothing when there is
    /// no such account. The caller must not tell the difference, because it shows who has an account.</summary>
    Task SendPasswordResetAsync(ForgotPasswordViewModel model);

    Task<OperationResult> ResetPasswordAsync(ResetPasswordViewModel model);
}
