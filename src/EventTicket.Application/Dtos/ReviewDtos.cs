using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Dtos;

public class ReviewQueryDto
{
    [Range(1, int.MaxValue), DefaultValue(1)]
    public int Page { get; set; } = 1;

    [Range(1, 50), DefaultValue(10)]
    public int PageSize { get; set; } = 10;
}

public class CreateReviewDto
{
    [Required, Range(ReviewRules.MinRating, ReviewRules.MaxRating)]
    public int? Rating { get; set; }

    [StringLength(ReviewRules.MaxCommentLength)]
    public string? Comment { get; set; }
}

/// <param name="AverageRating">Null when there are no reviews.</param>
/// <param name="Breakdown">The number of reviews for each rating, from 5 to 1.</param>
public record EventReviewsDto(double? AverageRating, IReadOnlyList<RatingCount> Breakdown, PagedDto<ReviewDto> Reviews);

/// <param name="Comment">Plain text written by a user. Encode it before adding it to a page.</param>
/// <param name="Reply">The organizer's reply, also plain text.</param>
public record ReviewDto(
    int Id,
    string Author,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAt,
    string? Reply,
    DateTimeOffset? RepliedAt);
