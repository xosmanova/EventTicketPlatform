namespace EventTicket.Application.Exports;

/// <summary>
/// The content of an export, whatever the file format. The type of a value decides its format: decimals are
/// amounts in AZN, DateTimes are shown with date and time, and booleans as Yes or No.
/// </summary>
public record ExportTable(string Name, IReadOnlyList<string> Headers, IReadOnlyList<object?[]> Rows);
