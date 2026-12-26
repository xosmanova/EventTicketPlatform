using EventTicket.Application.Interfaces;
using QRCoder;

namespace EventTicket.Infrastructure.Services;

public class QrCodeService : IQrCodeService
{
    public string GenerateDataUri(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);

        // PngByteQRCode does not need System.Drawing, so it also works on Linux.
        using var qrCode = new PngByteQRCode(data);
        return $"data:image/png;base64,{Convert.ToBase64String(qrCode.GetGraphic(pixelsPerModule: 8))}";
    }
}
