using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Jellyfin.Plugin.WizarrReset.Configuration;

namespace Jellyfin.Plugin.WizarrReset.Email;

public interface IMailSender
{
    Task SendAsync(PluginConfiguration config, MailAddress to, EmailContent content, CancellationToken ct);
}

/// <summary>Sends through the admin's SMTP server with STARTTLS. No extra libraries to ship.</summary>
internal sealed class SmtpMailSender : IMailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(PluginConfiguration config, MailAddress to, EmailContent content, CancellationToken ct)
    {
        var from = string.IsNullOrWhiteSpace(config.FromName)
            ? new MailAddress(config.FromAddress)
            : new MailAddress(config.FromAddress, config.FromName.Trim());

        using var message = new MailMessage(from, to)
        {
            Subject = content.Subject,
            Body = content.Text,
            IsBodyHtml = false,
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8,
            HeadersEncoding = Encoding.UTF8,
        };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(content.Html, Encoding.UTF8, MediaTypeNames.Text.Html));
        message.Headers.Add("Auto-Submitted", "auto-generated");

        using var smtp = new SmtpClient(config.SmtpHost.Trim(), config.SmtpPort)
        {
            EnableSsl = config.SmtpStartTls,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = (int)Timeout.TotalMilliseconds,
            UseDefaultCredentials = false,
        };
        if (!string.IsNullOrWhiteSpace(config.SmtpUsername))
        {
            smtp.Credentials = new NetworkCredential(config.SmtpUsername, config.SmtpPassword);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        await smtp.SendMailAsync(message, timeout.Token).ConfigureAwait(false);
    }
}

/// <summary>Shortens an address for logs: b***@example.com.</summary>
internal static class EmailMask
{
    public static string Mask(MailAddress address) =>
        string.Concat(address.User.AsSpan(0, 1), "***@", address.Host);
}
