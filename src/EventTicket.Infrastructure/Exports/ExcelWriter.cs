using ClosedXML.Excel;
using EventTicket.Application.Exports;

namespace EventTicket.Infrastructure.Exports;

internal static class ExcelWriter
{
    private const string MoneyFormat = "#,##0.00 \"AZN\"";
    private const string DateFormat = "yyyy-mm-dd hh:mm";
    private const double MinColumnWidth = 8;
    private const double MaxColumnWidth = 60;

    public static byte[] Write(ExportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(table.Name);

        for (var column = 0; column < table.Headers.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = table.Headers[column];
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        for (var row = 0; row < table.Rows.Count; row++)
        {
            for (var column = 0; column < table.Rows[row].Length; column++)
            {
                SetValue(sheet.Cell(row + 2, column + 1), table.Rows[row][column]);
            }
        }

        sheet.Columns(1, table.Headers.Count).AdjustToContents(MinColumnWidth, MaxColumnWidth);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case string text:
                cell.Value = text;
                // Excel's own way to escape text: the value stays as it is, and it is not read as a formula
                // even when somebody edits the cell.
                if (FormulaInjection.IsRisky(text))
                {
                    cell.Style.IncludeQuotePrefix = true;
                }
                break;
            case bool yes:
                cell.Value = yes ? "Yes" : "No";
                break;
            case int number:
                cell.Value = number;
                break;
            case decimal amount:
                cell.Value = amount;
                cell.Style.NumberFormat.Format = MoneyFormat;
                break;
            case DateTime date:
                cell.Value = date;
                cell.Style.DateFormat.Format = DateFormat;
                break;
            default:
                throw new ArgumentException($"Values of type {value.GetType()} cannot be exported.");
        }
    }
}
