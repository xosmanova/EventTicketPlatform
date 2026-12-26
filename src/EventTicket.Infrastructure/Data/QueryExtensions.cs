using EventTicket.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Data;

internal static class QueryExtensions
{
    /// <summary>Page numbers outside the valid range are moved to the first or last page.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, int pageNumber, int pageSize)
    {
        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        pageNumber = Math.Clamp(pageNumber, 1, totalPages);

        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T>(items, pageNumber, totalPages, totalCount);
    }
}
