using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Dtos;

/// <summary>Turns the results of the services into API DTOs. Dates get an explicit UTC offset.</summary>
public static class DtoMappings
{
    public static PagedDto<EventSummaryDto> ToDto(this PagedResult<EventCardViewModel> list, EventQueryDto query)
    {
        // The service moves page numbers that are too high to the last page. API clients get an empty page
        // instead, so a client that reads until there are no more items stops.
        var isPastLastPage = query.Page > list.TotalPages;
        var items = isPastLastPage ? [] : list.Items.Select(ToDto).ToList();

        return new PagedDto<EventSummaryDto>(items, query.Page, query.PageSize, list.TotalCount, list.TotalPages);
    }

    public static EventSummaryDto ToDto(this EventCardViewModel ev) => new(
        ev.Id, ev.Title, ev.ImageUrl, ev.CategoryName, ev.VenueName, ev.City,
        BakuTime.WithOffset(ev.StartDate), ev.MinPrice, ev.IsSoldOut);

    public static FavoritesDto ToDto(this FavoritesViewModel favorites) => new(
        favorites.Upcoming.Select(ToDto).ToList(), favorites.Past.Select(ToDto).ToList());

    public static EventDetailsDto ToDto(this EventDetailsViewModel ev) => new(
        ev.Id, ev.Title, ev.Description, ev.ImageUrl, ev.CategoryName, ev.VenueName, ev.VenueCity, ev.VenueAddress,
        BakuTime.WithOffset(ev.StartDate), BakuTime.WithOffset(ev.EndDate), ev.IsOnSale, ev.HasReservedSeating,
        ev.TicketTypes.Select(t => new TicketTypeDto(t.Id, t.Name, t.Price, t.Remaining)).ToList());

    public static EventReviewsDto ToDto(this EventReviewsViewModel reviews, ReviewQueryDto query)
    {
        // As with events, a page after the last one is empty.
        var list = reviews.Reviews;
        var items = query.Page > list.TotalPages ? [] : list.Items.Select(ToDto).ToList();

        return new EventReviewsDto(
            reviews.AverageRating,
            reviews.Breakdown,
            new PagedDto<ReviewDto>(items, query.Page, query.PageSize, list.TotalCount, list.TotalPages));
    }

    public static ReviewDto ToDto(this ReviewViewModel review) => new(
        review.Id, review.AuthorName, review.Rating, review.Comment, BakuTime.WithOffset(review.CreatedAt),
        review.ManagerReply, review.RepliedAt is { } repliedAt ? BakuTime.WithOffset(repliedAt) : null);

    public static CategoryDto ToDto(this CategoryViewModel category) => new(category.Id, category.Name);

    public static VenueDto ToDto(this VenueViewModel venue) =>
        new(venue.Id, venue.Name, venue.City, venue.Address, venue.Capacity);

    public static MyTicketsDto ToDto(this MyTicketsViewModel tickets) => new(
        tickets.ValidTickets.Select(e => new EventTicketsDto(
            e.EventId, e.Title, BakuTime.WithOffset(e.StartDate), e.VenueName, e.City, e.IsPast,
            e.Tickets.Select(t => new TicketDto(t.Code, t.TicketTypeName, t.PaidPrice, t.DiscountAmount, t.IsCheckedIn, t.Seat.ToDto())).ToList())).ToList(),
        tickets.InvalidTickets.Select(e => new InvalidEventTicketsDto(
            e.Title, BakuTime.WithOffset(e.StartDate), e.VenueName, e.City, e.IsEventCancelled,
            e.Lines.Select(l => new InvalidTicketsDto(l.TicketTypeName, l.PaidPrice, l.Count, l.IsRefunded)).ToList())).ToList());

    private static SeatDto? ToDto(this SeatLabel? seat) =>
        seat is null ? null : new SeatDto(seat.Section, seat.Row, seat.Number);

    /// <summary>Returns null when the result has no ticket details, because the ticket is not the manager's.</summary>
    public static CheckedInTicketDto? ToDto(this CheckInResultViewModel result) =>
        result is { EventTitle: { } title, EventStartDate: { } startDate, TicketTypeName: { } type, AttendeeName: { } name }
            ? new CheckedInTicketDto(
                title, BakuTime.WithOffset(startDate), type, name,
                result.CheckedInAt is { } checkedInAt ? BakuTime.WithOffset(checkedInAt) : null,
                result.Seat.ToDto())
            : null;
}
