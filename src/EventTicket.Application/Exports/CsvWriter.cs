using System.Globalization;
using System.Text;

namespace EventTicket.Application.Exports;

public static class CsvWriter
{
    public static byte[] Write(ExportTable table)
    {
        var csv = new StringBuilder();
        AppendRow(csv, table.Headers);
        foreach (var row in table.Rows)
        {
            AppendRow(csv, row.Select(Format));
        }

        // Without the byte order mark, Excel does not read the file as UTF-8 and breaks letters such as ə.
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static void AppendRow(StringBuilder csv, IEnumerable<string> values) =>
        csv.AppendJoin(',', values.Select(Quote)).Append("\r\n");

    // Only text can be a formula. Escaping numbers would turn them into text.
    private static string Format(object? value) => value switch
    {
        null => "",
        string text => FormulaInjection.Escape(text),
        bool yes => yes ? "Yes" : "No",
        decimal amount => amount.ToString("0.00", CultureInfo.InvariantCulture),
        DateTime date => date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new ArgumentException($"Values of type {value.GetType()} cannot be exported.")
    };

    private static string Quote(string value) =>
        value.AsSpan().ContainsAny(",\"\r\n") ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
