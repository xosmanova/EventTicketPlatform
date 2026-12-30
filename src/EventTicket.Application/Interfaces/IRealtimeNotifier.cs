namespace EventTicket.Application.Interfaces;

/// <summary>
/// Tells open pages about something that has just happened. Call it after the transaction is committed.
/// The methods only queue the message, so they neither wait nor throw, and the action never fails because of them.
/// </summary>
public interface IRealtimeNotifier
{
    /// <summary>Tickets were sold or refunded, or the manager changed the ticket types.</summary>
    void TicketsChanged(int eventId);

    /// <summary>A seat was selected or given back, so only the seat maps change and not the sales.</summary>
    void SeatsChanged(int eventId);

    void TicketCheckedIn(int eventId);

    /// <summary>A manager created an event or changed one, so it waits for approval.</summary>
    void EventSubmitted(int eventId, bool isNew);

    void EventApproved(int eventId);

    void EventRejected(int eventId, string reason);

    void EventCancelled(int eventId, bool byAdmin);
}
