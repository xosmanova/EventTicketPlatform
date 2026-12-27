namespace EventTicket.Application.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int TotalPages, int TotalCount);
