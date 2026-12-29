using EventTicket.Application.Interfaces;
using QRCoder;

namespace EventTicket.Infrastructure.Services;

public class QrCodeService : IQrCodeService
{
    public string GenerateDataUri(string content) =>
        $"data:image/png;base64,{Convert.ToBase64String(GeneratePng(content))}";

    public byte[] GeneratePng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);

        // PngByteQRCode does not need System.Drawing, so it also works on Linux.
        using var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule: 8);
    }
}
