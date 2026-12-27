using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>User management. Admins cannot change their own role or lock their own account.</summary>
public interface IAdminUserService
{
    Task<PagedResult<AdminUserViewModel>> GetUsersAsync(string? search, int pageNumber);

    Task<OperationResult> ChangeRoleAsync(string currentAdminId, string userId, string? role);

    Task<OperationResult> LockAsync(string currentAdminId, string userId);

    Task<OperationResult> UnlockAsync(string userId);
}
