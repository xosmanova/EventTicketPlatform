using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IProfileService
{
    /// <summary>Returns the user's details and all their orders, or null if the user does not exist.</summary>
    Task<ProfileViewModel?> GetProfileAsync(string userId);

    Task<OperationResult> UpdateAsync(string userId, ProfileFormViewModel form);

    /// <summary>Saves the language of the user's emails and PDF tickets. It is also the language of the website after a login.</summary>
    Task SetLanguageAsync(string userId, string language);

    /// <summary>Changes the password if the current one is correct. The user stays logged in here,
    /// but their other sessions and API tokens stop working.</summary>
    Task<OperationResult> ChangePasswordAsync(string userId, ChangePasswordViewModel model);
}
