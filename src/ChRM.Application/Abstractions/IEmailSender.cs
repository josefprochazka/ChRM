namespace ChRM.Application.Abstractions;

/// <summary>Odesílání e-mailů. Lokálně SMTP do Mailpitu, v Azure Communication Services Email.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);
