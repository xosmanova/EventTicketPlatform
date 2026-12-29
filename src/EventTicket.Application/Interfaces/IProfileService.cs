using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IProfileService
{
    /// <summary>Returns the user's details and all their orders, or null if the user does not exist.</summary>
    Task<ProfileViewModel?> GetProfileAsync(string userId);

    Task<OperationResult> UpdateAsync(string userId, ProfileFormViewModel form);

    /// <summary>Changes the password if the current one is correct. The user stays logged in here,
    /// but their other sessions and API tokens stop working.</summary>
    Task<OperationResult> ChangePasswordAsync(string userId, ChangePasswordViewModel model);
}
