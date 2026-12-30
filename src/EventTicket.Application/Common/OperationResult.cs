namespace EventTicket.Application.Common;

public record OperationResult(IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;

    /// <summary>The item does not exist or does not belong to the current user. Controllers answer with a 404 page,
    /// so the text of this error is never shown.</summary>
    public bool IsNotFound { get; init; }

    /// <summary>The user is not allowed to do this, for example before confirming their email address.</summary>
    public bool IsForbidden { get; init; }

    public static OperationResult Success() => new([]);

    public static OperationResult Failure(params string[] errors) => new(errors);

    public static OperationResult NotFound() => new(["The item was not found."]) { IsNotFound = true };
}

public record OperationResult<T>(T? Value, IReadOnlyList<string> Errors) : OperationResult(Errors)
{
    public static OperationResult<T> Success(T value) => new(value, []);

    public static new OperationResult<T> Failure(params string[] errors) => new(default, errors);

    public static new OperationResult<T> NotFound() => new(default, OperationResult.NotFound().Errors) { IsNotFound = true };
}
