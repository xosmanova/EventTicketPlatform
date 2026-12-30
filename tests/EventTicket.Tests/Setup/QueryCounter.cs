using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EventTicket.Tests.Setup;

/// <summary>
/// Counts the SELECT commands that EF Core sends to the database for the given action. Those of background
/// services do not count, because they do not run in the action's async flow.
/// </summary>
public class QueryCounter : DbCommandInterceptor
{
    private readonly AsyncLocal<StrongBox<int>?> _count = new();

    public async Task<int> CountAsync(Func<Task> action)
    {
        var count = new StrongBox<int>();
        _count.Value = count;
        await action();
        return count.Value;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (_count.Value is { } count)
        {
            Interlocked.Increment(ref count.Value);
        }

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
