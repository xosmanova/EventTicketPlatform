namespace EventTicket.Application.Interfaces;

public interface IQrCodeService
{
    /// <summary>Returns a PNG QR code as a data URI that can be used as an image source.</summary>
    string GenerateDataUri(string content);
}
