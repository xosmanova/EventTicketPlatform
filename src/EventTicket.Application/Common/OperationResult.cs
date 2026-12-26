namespace EventTicket.Application.Common;

public record OperationResult(IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;

    public static OperationResult Success() => new([]);

    public static OperationResult Failure(params string[] errors) => new(errors);
}
