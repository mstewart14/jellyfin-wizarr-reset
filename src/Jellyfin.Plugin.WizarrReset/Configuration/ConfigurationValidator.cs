using System.Net.Mail;

namespace Jellyfin.Plugin.WizarrReset.Configuration;

/// <summary>Checks a configuration before anything is sent with it.</summary>
internal static class ConfigurationValidator
{
    /// <summary>Returns the problems that stop the Wizarr side from working. Empty means usable.</summary>
    public static IReadOnlyList<string> WizarrProblems(PluginConfiguration config)
    {
        var problems = new List<string>();
        if (!IsHttpUrl(config.WizarrUrl))
        {
            problems.Add("The Wizarr URL must be an absolute http:// or https:// address.");
        }

        if (string.IsNullOrWhiteSpace(config.WizarrApiKey))
        {
            problems.Add("The Wizarr API key is missing.");
        }

        if (!string.IsNullOrWhiteSpace(config.WizarrPublicUrl) && !IsHttpUrl(config.WizarrPublicUrl))
        {
            problems.Add("The public Wizarr URL must be an absolute http:// or https:// address.");
        }

        return problems;
    }

    /// <summary>
    /// Compares the "Wizarr server name" setting with the Jellyfin servers Wizarr manages.
    /// Returns null when the setting will match, else what to change.
    /// </summary>
    public static string? ServerNameProblem(string? configured, IReadOnlyList<string> jellyfinServers)
    {
        if (jellyfinServers.Count == 0)
        {
            return "Wizarr manages no Jellyfin server, so it has no Jellyfin accounts to reset.";
        }

        var names = string.Join(", ", jellyfinServers.Select(n => "\"" + n + "\""));
        var name = configured?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return jellyfinServers.Count == 1
                ? null
                : "Wizarr manages more than one Jellyfin server (" + names + "). Set \"Server name in Wizarr\" to one of them.";
        }

        return jellyfinServers.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase))
            ? null
            : "Wizarr has no Jellyfin server named \"" + name + "\". Its Jellyfin servers: " + names
                + ". Use one of these" + (jellyfinServers.Count == 1 ? ", or leave the field empty." : ".");
    }

    /// <summary>Returns the problems that stop e-mail from working. Empty means usable.</summary>
    public static IReadOnlyList<string> EmailProblems(PluginConfiguration config)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(config.SmtpHost))
        {
            problems.Add("The SMTP host is missing.");
        }

        if (config.SmtpPort is < 1 or > 65535)
        {
            problems.Add("The SMTP port must be between 1 and 65535.");
        }
        else if (config.SmtpPort == 465)
        {
            // System.Net.Mail only speaks STARTTLS; port 465 expects TLS from the first byte and would hang.
            problems.Add("Port 465 (implicit TLS) is not supported. Use port 587 with STARTTLS.");
        }

        if (!string.IsNullOrWhiteSpace(config.SmtpUsername) && !config.SmtpStartTls)
        {
            problems.Add("Turn on STARTTLS when a username is set, or the password crosses the network in clear text.");
        }

        if (!MailAddress.TryCreate(config.FromAddress, out _))
        {
            problems.Add("The sender address is not a valid e-mail address.");
        }

        if (!config.EmailBody.Contains("{link}", StringComparison.Ordinal))
        {
            problems.Add("The e-mail text must contain {link}.");
        }

        return problems;
    }

    /// <summary>Returns every problem, Wizarr first.</summary>
    public static IReadOnlyList<string> AllProblems(PluginConfiguration config) =>
        [.. WizarrProblems(config), .. EmailProblems(config)];

    /// <summary>Returns the address used in e-mailed links.</summary>
    /// <remarks>Always ends in "/", so a Wizarr under a sub-path keeps it when "reset/..." is added.</remarks>
    public static Uri PublicBaseUrl(PluginConfiguration config) =>
        new((string.IsNullOrWhiteSpace(config.WizarrPublicUrl) ? config.WizarrUrl : config.WizarrPublicUrl).Trim().TrimEnd('/') + "/");

    private static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment)
        && string.IsNullOrEmpty(uri.UserInfo);
}
