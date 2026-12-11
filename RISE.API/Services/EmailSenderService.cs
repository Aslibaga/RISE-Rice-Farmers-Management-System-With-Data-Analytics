using System.Net;
using System.Net.Mail;

namespace RISE.API.Services;

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task<bool> SendPasswordResetAsync(string email, string resetLink, CancellationToken ct = default);
}

/// <summary>
/// SMTP email delivery configured through environment variables:
/// RISE_SMTP_HOST, RISE_SMTP_PORT, RISE_SMTP_USER, RISE_SMTP_PASSWORD,
/// RISE_SMTP_FROM, RISE_SMTP_USE_SSL.
/// </summary>
public sealed class EmailSenderService : IEmailSender
{
    private readonly ILogger<EmailSenderService> _logger;
    private readonly string? _host;
    private readonly int _port;
    private readonly string? _user;
    private readonly string? _password;
    private readonly string _from;
    private readonly bool _useSsl;

    public EmailSenderService(ILogger<EmailSenderService> logger)
    {
        _logger = logger;
        _host = Environment.GetEnvironmentVariable("RISE_SMTP_HOST");
        _port = int.TryParse(Environment.GetEnvironmentVariable("RISE_SMTP_PORT"), out var port) ? port : 587;
        _user = Environment.GetEnvironmentVariable("RISE_SMTP_USER");
        _password = Environment.GetEnvironmentVariable("RISE_SMTP_PASSWORD");
        _from = Environment.GetEnvironmentVariable("RISE_SMTP_FROM") ?? _user ?? "no-reply@rise.local";
        _useSsl = string.Equals(Environment.GetEnvironmentVariable("RISE_SMTP_USE_SSL"), "true", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_host);

    public async Task<bool> SendPasswordResetAsync(string email, string resetLink, CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            _logger.LogWarning("Password reset email was not sent because SMTP is not configured. Set RISE_SMTP_HOST.");
            return false;
        }

        try
        {
            using var client = new SmtpClient(_host, _port) { EnableSsl = _useSsl };
            if (!string.IsNullOrWhiteSpace(_user))
                client.Credentials = new NetworkCredential(_user, _password);
            using var message = new MailMessage
            {
                From = new MailAddress(_from),
                Subject = "RISE password reset",
                Body = $"Use the following link to reset your RISE account password:\n\n{resetLink}\n\nThis link expires in one hour. If you did not request it, ignore this email.",
                IsBodyHtml = false
            };
            message.To.Add(email);
            await client.SendMailAsync(message, ct);
            _logger.LogInformation("Password reset email sent to {Email}.", email);
            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not send password reset email to {Email}.", email);
            return false;
        }
    }
}
