namespace EventTicket.Application.Interfaces;

public interface IFileStorage
{
    /// <summary>Saves the file under a new random name and returns its URL.</summary>
    Task<string> SaveAsync(Stream content, string extension);

    /// <summary>Deletes a stored file. URLs that this storage did not create are ignored.</summary>
    void Delete(string? url);
}
