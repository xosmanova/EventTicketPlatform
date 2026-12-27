using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EventTicket.Tests.Setup;

/// <summary>Counts the SELECT commands that EF Core sends to the database.</summary>
public class QueryCounter : DbCommandInterceptor
{
    private int _count;

    public async Task<int> CountAsync(Func<Task> action)
    {
        Interlocked.Exchange(ref _count, 0);
        await action();
        return _count;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
