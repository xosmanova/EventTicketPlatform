using System.Collections.Concurrent;

namespace EventTicket.Infrastructure.Email;

/// <summary>Limits emails that anyone can ask for to one per minute and account,
/// so nobody can fill the mailbox of someone else.</summary>
public class EmailCooldown(TimeProvider timeProvider)
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastSent = new();

    /// <summary>False when an email of this kind was already sent to the user in the last minute.</summary>
    public bool TryStart(string kind, string userId)
    {
        var now = timeProvider.GetUtcNow();
        foreach (var (oldKey, sent) in _lastSent)
        {
            if (now - sent >= Interval)
            {
                _lastSent.TryRemove(KeyValuePair.Create(oldKey, sent));
            }
        }

        return _lastSent.TryAdd($"{kind}:{userId}", now);
    }
}
