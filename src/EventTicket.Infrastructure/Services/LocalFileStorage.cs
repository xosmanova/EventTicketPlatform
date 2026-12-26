using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Hosting;

namespace EventTicket.Infrastructure.Services;

/// <summary>Stores files in wwwroot/uploads.</summary>
public class LocalFileStorage(IWebHostEnvironment environment) : IFileStorage
{
    private const string UrlPrefix = "/uploads/";

    // WebRootPath is null when wwwroot does not exist.
    private string Folder => Path.Combine(
        environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "uploads");

    public async Task<string> SaveAsync(Stream content, string extension)
    {
        Directory.CreateDirectory(Folder);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var file = new FileStream(Path.Combine(Folder, fileName), FileMode.CreateNew);
        await content.CopyToAsync(file);

        return UrlPrefix + fileName;
    }

    public void Delete(string? url)
    {
        if (url is null || !url.StartsWith(UrlPrefix, StringComparison.Ordinal))
        {
            return;
        }

        // GetFileName drops any folder part, so nothing outside the uploads folder can be deleted.
        var path = Path.Combine(Folder, Path.GetFileName(url));
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
