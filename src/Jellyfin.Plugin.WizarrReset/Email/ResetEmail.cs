using System.Globalization;
using System.Net;
using System.Text;

namespace Jellyfin.Plugin.WizarrReset.Email;

/// <summary>A composed e-mail: the subject plus a plain-text and an HTML body.</summary>
public sealed record EmailContent(string Subject, string Text, string Html);

/// <summary>
/// Fills the admin's templates. Values are inserted as data: HTML-encoded in the HTML body and
/// stripped of line breaks in the subject, so a username can never add markup or mail headers.
/// </summary>
internal static class ResetEmail
{
    public static EmailContent Compose(
        string subjectTemplate,
        string bodyTemplate,
        string username,
        string serverName,
        Uri link,
        DateTimeOffset expiresAt)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["{username}"] = username,
            ["{server}"] = string.IsNullOrWhiteSpace(serverName) ? "Jellyfin" : serverName,
            ["{link}"] = link.AbsoluteUri,
            ["{expires}"] = expiresAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
        };

        var subject = SingleLine(Fill(subjectTemplate, values, encode: false));
        var text = Fill(bodyTemplate, values, encode: false);
        return new EmailContent(subject, text, ToHtml(bodyTemplate, values, link));
    }

    /// <summary>Builds the e-mail an admin sends to check the SMTP settings.</summary>
    public static EmailContent Test(string serverName)
    {
        var server = string.IsNullOrWhiteSpace(serverName) ? "Jellyfin" : serverName;
        var text = $"This is a test from the Wizarr Password Reset plugin on {server}.\n" +
                   "E-mail works: reset links will arrive like this message.\n";
        return new EmailContent(SingleLine($"Test e-mail from {server}"), text, ToHtmlParagraphs(WebUtility.HtmlEncode(text)));
    }

    private static string Fill(string template, Dictionary<string, string> values, bool encode)
    {
        var builder = new StringBuilder(template);
        foreach (var (key, value) in values)
        {
            builder.Replace(key, encode ? WebUtility.HtmlEncode(value) : value);
        }

        return builder.ToString();
    }

    private static string ToHtml(string bodyTemplate, Dictionary<string, string> values, Uri link)
    {
        // Encode the admin's template first, then put in encoded values; the link becomes a real anchor.
        var encodedLink = WebUtility.HtmlEncode(link.AbsoluteUri);
        var html = Fill(WebUtility.HtmlEncode(bodyTemplate), values.Where(kv => kv.Key != "{link}")
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal), encode: true);
        html = html.Replace("{link}", $"<a href=\"{encodedLink}\">{encodedLink}</a>", StringComparison.Ordinal);
        return ToHtmlParagraphs(html);
    }

    private static string ToHtmlParagraphs(string encoded)
    {
        var paragraphs = encoded.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => "<p>" + p.Replace("\n", "<br>", StringComparison.Ordinal) + "</p>");
        return "<!DOCTYPE html><html><body style=\"font-family:sans-serif;line-height:1.5\">"
               + string.Concat(paragraphs) + "</body></html>";
    }

    private static string SingleLine(string value) =>
        string.Join(' ', value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
