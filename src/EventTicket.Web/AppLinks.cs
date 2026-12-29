using EventTicket.Application.Interfaces;

namespace EventTicket.Web;

public class AppLinks(AppUrls appUrls, LinkGenerator linkGenerator) : IAppLinks
{
    public string Home() => Action("Index", "Home");

    public string Events() => Action("Index", "Events");

    public string Event(int eventId) => Action("Details", "Events", new { id = eventId });

    public string EditEvent(int eventId) => Action("Edit", "Events", new { area = "Manager", id = eventId });

    public string MyTickets() => Action("Index", "Tickets");

    public string ConfirmEmail(string userId, string token) => Action("ConfirmEmail", "Account", new { userId, token });

    public string ResetPassword(string userId, string token) => Action("ResetPassword", "Account", new { userId, token });

    private string Action(string action, string controller, object? values = null) =>
        appUrls.ToAbsolute(linkGenerator.GetPathByAction(action, controller, values)
            ?? throw new InvalidOperationException($"There is no page {controller}.{action}."));
}
