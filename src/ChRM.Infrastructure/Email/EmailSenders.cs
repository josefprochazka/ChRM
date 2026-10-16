using Azure;
using Azure.Communication.Email;
using ChRM.Application.Abstractions;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using AcsEmailMessage = Azure.Communication.Email.EmailMessage;
using EmailMessage = ChRM.Application.Abstractions.EmailMessage;

namespace ChRM.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Smtp (lokálně Mailpit), Acs (Azure Communication Services) nebo None (nic se neodešle).</summary>
    public string Provider { get; set; } = "None";

    public string FromAddress { get; set; } = "noreply@chrm.local";

    public string FromName { get; set; } = "ChRM";

    public SmtpSettings Smtp { get; set; } = new();

    public string? AcsConnectionString { get; set; }

    public sealed class SmtpSettings
    {
        public string Host { get; set; } = "localhost";

        public int Port { get; set; } = 1025;

        public bool UseTls { get; set; }

        public string? UserName { get; set; }

        public string? Password { get; set; }
    }
}

/// <summary>SMTP přes MailKit – lokálně do Mailpitu (webové UI na http://localhost:8025).</summary>
internal sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(
            settings.Smtp.Host,
            settings.Smtp.Port,
            settings.Smtp.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None,
            cancellationToken);
        if (!string.IsNullOrEmpty(settings.Smtp.UserName))
        {
            await client.AuthenticateAsync(settings.Smtp.UserName, settings.Smtp.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}

// Ukázka: Azure Communication Services Email – produkční odesílání přes Azure SDK.
internal sealed class AcsEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailClient _client = new(options.Value.AcsConnectionString
        ?? throw new InvalidOperationException("Chybí Email:AcsConnectionString."));

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var content = new EmailContent(message.Subject) { Html = message.HtmlBody, PlainText = message.TextBody };
        var acsMessage = new AcsEmailMessage(options.Value.FromAddress, message.To, content);
        await _client.SendAsync(WaitUntil.Started, acsMessage, cancellationToken);
    }
}

/// <summary>Nic neodesílá – jen zaloguje, že e-mail byl potlačen. Obsah ani adresát se nelogují (token, osobní údaje).</summary>
internal sealed partial class NullEmailSender(ILogger<NullEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        LogSuppressed(logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-mail was not sent: Email:Provider is 'None'")]
    private static partial void LogSuppressed(ILogger logger);
}
