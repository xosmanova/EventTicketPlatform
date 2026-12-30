using EventTicket.Application.Resources;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

/// <summary>The errors of ASP.NET Core Identity that users can see, in the current language.</summary>
public class LocalizedIdentityErrors(IStringLocalizer<Texts> texts) : IdentityErrorDescriber
{
    public override IdentityError DefaultError() =>
        Create(nameof(DefaultError), texts["An unknown failure has occurred."]);

    public override IdentityError ConcurrencyFailure() =>
        Create(nameof(ConcurrencyFailure), texts["Somebody else changed this account at the same time. Try again."]);

    public override IdentityError PasswordMismatch() =>
        Create(nameof(PasswordMismatch), texts["The current password is incorrect."]);

    public override IdentityError InvalidToken() =>
        Create(nameof(InvalidToken), texts["This link is not valid or has expired. Ask for a new one."]);

    // The user name is always the email address.
    public override IdentityError InvalidUserName(string? userName) => InvalidAddress(nameof(InvalidUserName));

    public override IdentityError InvalidEmail(string? email) => InvalidAddress(nameof(InvalidEmail));

    public override IdentityError DuplicateUserName(string userName) => DuplicateAddress(nameof(DuplicateUserName));

    public override IdentityError DuplicateEmail(string email) => DuplicateAddress(nameof(DuplicateEmail));

    public override IdentityError PasswordTooShort(int length) =>
        Create(nameof(PasswordTooShort), texts["Passwords must be at least {0} characters.", length]);

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Create(
        nameof(PasswordRequiresUniqueChars), texts["Passwords must use at least {0} different characters.", uniqueChars]);

    public override IdentityError PasswordRequiresNonAlphanumeric() => Create(
        nameof(PasswordRequiresNonAlphanumeric), texts["Passwords must have at least one non alphanumeric character."]);

    public override IdentityError PasswordRequiresDigit() =>
        Create(nameof(PasswordRequiresDigit), texts["Passwords must have at least one digit ('0'-'9')."]);

    public override IdentityError PasswordRequiresLower() =>
        Create(nameof(PasswordRequiresLower), texts["Passwords must have at least one lowercase ('a'-'z')."]);

    public override IdentityError PasswordRequiresUpper() =>
        Create(nameof(PasswordRequiresUpper), texts["Passwords must have at least one uppercase ('A'-'Z')."]);

    private IdentityError InvalidAddress(string code) => Create(code, texts["This email address is not valid."]);

    private IdentityError DuplicateAddress(string code) =>
        Create(code, texts["An account with this email already exists."]);

    private static IdentityError Create(string code, string description) =>
        new() { Code = code, Description = description };
}
