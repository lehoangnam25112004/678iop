using System.Net;
using System.Net.Mail;

namespace _678iop.Services;

public sealed class SmtpEmailSender(
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<SmtpEmailSender> _logger) : IAuthEmailSender
{
    public async Task<bool> SendAsync(
        string recipient,
        string subject,
        string htmlBody,
        string authenticationUrl)
    {
        var decodedUrl = WebUtility.HtmlDecode(authenticationUrl);
        if (environment.IsDevelopment())
        {
            _logger.LogWarning("=== [DEV_AUTH_LINK] === {Url}", decodedUrl);
        }

        var smtpPassword = configuration["Smtp:Password"];
        if (string.IsNullOrWhiteSpace(smtpPassword))
        {
            if (environment.IsDevelopment())
            {
                _logger.LogWarning("SMTP email was not sent because Smtp:Password is not configured.");
                return false;
            }

            throw new InvalidOperationException("Smtp:Password must be configured outside Development.");
        }

        var host = configuration["Smtp:Host"];
        var username = FirstConfigured("Smtp:Username", "Smtp:UserName");
        var senderEmail = FirstConfigured("Smtp:SenderEmail", "Smtp:FromAddress");
        var senderName = FirstConfigured("Smtp:SenderName", "Smtp:FromName");

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(senderEmail))
        {
            throw new InvalidOperationException(
                "Smtp:Host, Smtp:Username, and Smtp:SenderEmail must be configured.");
        }

        if (!int.TryParse(configuration["Smtp:Port"], out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Smtp:Port must be a valid TCP port.");
        }

        if (!bool.TryParse(configuration["Smtp:EnableSsl"], out var enableSsl))
        {
            throw new InvalidOperationException("Smtp:EnableSsl must be configured as true or false.");
        }

        var deliveryAddress = recipient;
        if (environment.IsDevelopment())
        {
            var redirectAddress = configuration["EmailSettings:TestRedirectEmail"];
            if (!MailAddress.TryCreate(redirectAddress, out var parsedRedirect))
            {
                _logger.LogWarning(
                    "SMTP email was not sent because EmailSettings:TestRedirectEmail is missing or invalid.");
                return false;
            }

            deliveryAddress = parsedRedirect.Address;
        }

        using var message = new MailMessage
        {
            From = string.IsNullOrWhiteSpace(senderName)
                ? new MailAddress(senderEmail)
                : new MailAddress(senderEmail, senderName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(deliveryAddress);

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, smtpPassword)
        };

        try
        {
            await client.SendMailAsync(message);
            return true;
        }
        catch (SmtpException exception)
        {
            _logger.LogError(exception, "SMTP email could not be sent.");
            return false;
        }
    }

    private string? FirstConfigured(string primaryKey, string fallbackKey)
    {
        var primary = configuration[primaryKey];
        return string.IsNullOrWhiteSpace(primary) ? configuration[fallbackKey] : primary;
    }
}
