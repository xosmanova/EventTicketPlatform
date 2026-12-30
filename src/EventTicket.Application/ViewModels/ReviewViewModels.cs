using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;

namespace EventTicket.Application.ViewModels;

// All dates in these models are in Azerbaijan time.

/// <summary>The public reviews of an event. Hidden reviews are not included or counted.</summary>
public class EventReviewsViewModel
{
    /// <summary>Null when there are no reviews.</summary>
    public double? AverageRating { get; init; }

    public int Count { get; init; }

    /// <summary>One entry for each rating, from 5 to 1.</summary>
    public required IReadOnlyList<RatingCount> Breakdown { get; init; }

    public required PagedResult<ReviewViewModel> Reviews { get; init; }

    public bool HasEnded { get; init; }

    /// <summary>True when the visitor can write a review and has not done so yet.</summary>
    public bool CanReview { get; init; }

    /// <summary>The visitor's own review, also when it is hidden.</summary>
    public OwnReviewViewModel? OwnReview { get; init; }
}

public record RatingCount(int Rating, int Count);

public record OwnReviewViewModel(int Rating, bool IsHidden);

public class ReviewViewModel
{
    public int Id { get; init; }
    public required string AuthorName { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? ManagerReply { get; init; }
    public DateTime? RepliedAt { get; init; }
}

public class ReviewFormViewModel
{
    [Required(ErrorMessage = "Choose a rating.")]
    [Range(ReviewRules.MinRating, ReviewRules.MaxRating)]
    [Display(Name = "Rating")]
    public int? Rating { get; set; }

    [StringLength(ReviewRules.MaxCommentLength)]
    [Display(Name = "Comment")]
    public string? Comment { get; set; }
}

public class ReviewEditViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }

    /// <summary>True when the user changes an existing review.</summary>
    public bool HasReview { get; init; }

    public required ReviewFormViewModel Form { get; set; }
}

/// <summary>A review in the Manager and Admin panels.</summary>
public class PanelReviewViewModel
{
    public int Id { get; init; }
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public required string AuthorName { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool IsHidden { get; init; }
    public string? ManagerReply { get; init; }
}

public record EventOption(int Id, string Title);

public class ManagerReviewsViewModel
{
    /// <summary>Null when the reviews of all events are shown.</summary>
    public int? EventId { get; init; }

    /// <summary>The manager's events that have reviews.</summary>
    public required IReadOnlyList<EventOption> Events { get; init; }

    public required PagedResult<PanelReviewViewModel> Reviews { get; init; }
}
