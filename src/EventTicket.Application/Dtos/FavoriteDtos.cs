using System.ComponentModel.DataAnnotations;

namespace EventTicket.Application.Dtos;

public class AddFavoriteDto
{
    [Range(1, int.MaxValue)]
    public int EventId { get; set; }
}

public record FavoritesDto(IReadOnlyList<EventSummaryDto> Upcoming, IReadOnlyList<EventSummaryDto> Past);
