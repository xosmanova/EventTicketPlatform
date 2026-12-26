using System.Linq.Expressions;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Infrastructure.Services;

internal static class ManagerEventRules
{
    public const string NotEditableMessage = "Cancelled events and events that have already started cannot be changed.";

    /// <summary>Cancelled events and approved events that have started are read-only.</summary>
    public static Expression<Func<Event, bool>> IsEditable(DateTime utcNow) =>
        e => e.Status != EventStatus.Cancelled && (e.Status != EventStatus.Approved || e.StartDate > utcNow);
}
