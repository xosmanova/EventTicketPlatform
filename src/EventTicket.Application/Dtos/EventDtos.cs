using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EventTicket.Application.Dtos;

public class EventQueryDto
{
    [Description("Text to look for in the title.")]
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    [Description("Exact city name, for example Baku.")]
    public string? City { get; set; }

    [Description("The day the event starts, in Azerbaijan time.")]
    public DateOnly? Date { get; set; }

    [Range(1, int.MaxValue), DefaultValue(1)]
    public int Page { get; set; } = 1;

    [Range(1, 50), DefaultValue(10)]
    public int PageSize { get; set; } = 10;
}

public record PagedDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public record EventSummaryDto(
    int Id,
    string Title,
    string? ImageUrl,
    string Category,
    string Venue,
    string City,
    DateTimeOffset StartsAt,
    decimal? MinPrice,
    bool IsSoldOut);

/// <param name="HasReservedSeating">Buyers have to choose their seats on the website. The API cannot sell them.</param>
public record EventDetailsDto(
    int Id,
    string Title,
    string Description,
    string? ImageUrl,
    string Category,
    string Venue,
    string City,
    string Address,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool IsOnSale,
    bool HasReservedSeating,
    IReadOnlyList<TicketTypeDto> TicketTypes);

public record TicketTypeDto(int Id, string Name, decimal Price, int Remaining);

public record CategoryDto(int Id, string Name);

public record VenueDto(int Id, string Name, string City, string Address, int Capacity);
