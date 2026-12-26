namespace EventTicket.Application.Common;

/// <summary>A file sent by the user. The stream must be seekable.</summary>
public record FileUpload(Stream Content, long Length);

/// <summary>Validation rules for uploaded images.</summary>
public static class ImageFile
{
    public const int MaxMegabytes = 5;
    public const long MaxBytes = MaxMegabytes * 1024 * 1024;

    /// <summary>
    /// Returns the file extension that matches the content, or null if it is not a JPEG, PNG or WebP image.
    /// The name and content type sent by the browser are ignored because they can be faked.
    /// </summary>
    public static async Task<string?> DetectExtensionAsync(Stream content)
    {
        var header = new byte[12];
        content.Position = 0;
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        content.Position = 0;

        return read < header.Length ? null : GetExtension(header);
    }

    private static string? GetExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return ".jpg";
        }

        if (header.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ".png";
        }

        return header.StartsWith("RIFF"u8) && header[8..].StartsWith("WEBP"u8) ? ".webp" : null;
    }
}
