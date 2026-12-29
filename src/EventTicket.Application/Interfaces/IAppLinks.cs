namespace EventTicket.Application.Interfaces;

/// <summary>Full addresses of pages for use in emails. They start with the App:BaseUrl setting.</summary>
public interface IAppLinks
{
    string Home();
    string Events();
    string Event(int eventId);
    string EditEvent(int eventId);
    string MyTickets();
    string ConfirmEmail(string userId, string token);
    string ResetPassword(string userId, string token);
}
