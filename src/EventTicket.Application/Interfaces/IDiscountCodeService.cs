using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

/// <summary>Discount codes of a manager's own events. Those of other managers are treated as not found.</summary>
public interface IDiscountCodeService
{
    Task<EventDiscountCodesViewModel?> GetForEventAsync(string managerId, int eventId);

    /// <summary>An empty form for a new code.</summary>
    Task<DiscountCodeEditViewModel?> GetNewAsync(string managerId, int eventId);

    Task<DiscountCodeEditViewModel?> GetForEditAsync(string managerId, int discountCodeId);

    Task<OperationResult> CreateAsync(string managerId, int eventId, DiscountCodeFormViewModel form);

    /// <summary>
    /// The maximum cannot go below the number of uses, and the code itself is fixed after the first order.
    /// Orders keep the discount they were bought with.
    /// </summary>
    Task<OperationResult> UpdateAsync(string managerId, int discountCodeId, DiscountCodeFormViewModel form);

    Task<OperationResult> SetActiveAsync(string managerId, int discountCodeId, bool isActive);
}
