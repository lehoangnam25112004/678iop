namespace _678iop.Services;

public interface IAuthEmailSender
{
    Task<bool> SendAsync(string recipient, string subject, string htmlBody, string authenticationUrl);
}
