using System.ComponentModel.DataAnnotations;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.ViewModels;

public class ProfileViewModel
{
    public string? Email { get; init; }
    public bool IsEmailConfirmed { get; init; }
    public required ProfileFormViewModel Form { get; init; }

    /// <summary>Always empty: passwords are never sent back to the page.</summary>
    public ChangePasswordViewModel Password { get; } = new();

    /// <summary>All orders of the user, newest first.</summary>
    public required IReadOnlyList<MyOrderViewModel> Orders { get; init; }
}

public class ProfileFormViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;
}

public class ChangePasswordViewModel
{
    [Required, DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 6, ErrorMessage = "The password must be between {2} and {1} characters long.")]
    [DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class MyOrderViewModel
{
    public int Id { get; init; }
    public required IReadOnlyList<string> EventTitles { get; init; }
    public decimal TotalPrice { get; init; }
    public OrderStatus Status { get; init; }

    /// <summary>In Azerbaijan time.</summary>
    public DateTime CreatedAt { get; init; }
}
