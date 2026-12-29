using EventTicket.Application.Exports;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ITicketPdfService
{
    /// <summary>The tickets of one of the user's own orders. Null when the order does not exist,
    /// belongs to someone else or its tickets are no longer valid.</summary>
    Task<ExportFile?> GetForOrderAsync(string userId, int orderId);

    /// <summary>Creates a PDF with every ticket of the order and its QR code.</summary>
    ExportFile Create(OrderSummaryViewModel order);
}
