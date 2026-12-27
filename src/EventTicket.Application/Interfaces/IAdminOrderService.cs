using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IAdminOrderService
{
    Task<PagedResult<AdminOrderViewModel>> GetOrdersAsync(OrderFilterViewModel filter);

    Task<AdminOrderDetailsViewModel?> GetDetailsAsync(int orderId);

    /// <summary>Refunds a paid order: its tickets stop being valid and its seats go back on sale.</summary>
    Task<OperationResult> RefundAsync(int orderId);
}
