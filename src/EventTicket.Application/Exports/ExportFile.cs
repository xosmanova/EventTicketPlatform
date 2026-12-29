namespace EventTicket.Application.Exports;

public enum ExportFormat
{
    Xlsx,
    Csv
}

public record ExportFile(byte[] Content, string ContentType, string FileName);
