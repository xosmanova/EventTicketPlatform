using System.Threading.Channels;
using EventTicket.Application.Interfaces;

namespace EventTicket.Web.Realtime;

/// <summary>
/// Messages that wait for the background service. It sends them one after the other with the data of that moment,
/// so an older number can never replace a newer one on a page.
/// </summary>
public class RealtimeNotifier : IRealtimeNotifier
{
    // Not bounded: a purchase must not wait for a full queue.
    private readonly Channel<Func<RealtimeSender, CancellationToken, Task>> _channel =
        Channel.CreateUnbounded<Func<RealtimeSender, CancellationToken, Task>>(
            new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<Func<RealtimeSender, CancellationToken, Task>> Reader => _channel.Reader;

    public void TicketsChanged(int eventId) => Enqueue((s, token) => s.TicketsChangedAsync(eventId, token));

    public void SeatsChanged(int eventId) => Enqueue((s, token) => s.AvailabilityChangedAsync(eventId, token));

    public void TicketCheckedIn(int eventId) => Enqueue((s, token) => s.SalesChangedAsync(eventId, token));

    public void EventSubmitted(int eventId, bool isNew) =>
        Enqueue((s, token) => s.EventSubmittedAsync(eventId, isNew, token));

    public void EventApproved(int eventId) => Enqueue((s, token) => s.EventApprovedAsync(eventId, token));

    public void EventRejected(int eventId, string reason) =>
        Enqueue((s, token) => s.EventRejectedAsync(eventId, reason, token));

    public void EventCancelled(int eventId, bool byAdmin) =>
        Enqueue((s, token) => s.EventCancelledAsync(eventId, byAdmin, token));

    private void Enqueue(Func<RealtimeSender, CancellationToken, Task> message) => _channel.Writer.TryWrite(message);
}
