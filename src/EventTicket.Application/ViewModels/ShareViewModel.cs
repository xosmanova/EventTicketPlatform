namespace EventTicket.Application.ViewModels;

/// <summary>What is needed to share a page. Both addresses are absolute.</summary>
public record ShareViewModel(string Title, string Description, string Url, string? ImageUrl);
