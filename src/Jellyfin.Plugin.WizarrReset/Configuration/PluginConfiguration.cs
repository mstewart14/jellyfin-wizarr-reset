using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.WizarrReset.Configuration;

/// <summary>
/// The saved settings. Jellyfin serialises this class to XML, so it keeps plain settable properties;
/// the checks live in <see cref="ConfigurationValidator"/>.
/// </summary>
public sealed class PluginConfiguration : BasePluginConfiguration
{
    public const string DefaultConfirmationMessage =
        "If this account has an e-mail address on file, a link to reset the password has been sent to it. " +
        "The link stays valid for 24 hours. There is nothing more to do here: you can close this window.";

    public const string DefaultEmailSubject = "Reset your password for {server}";

    public const string DefaultEmailBody =
        "Hello {username},\n\n" +
        "Someone asked to reset the password of your account on {server}.\n" +
        "Open this link to choose a new password:\n\n" +
        "{link}\n\n" +
        "The link works once and expires on {expires}.\n" +
        "If you did not ask for this, you can ignore this e-mail: your password stays the same.\n";

    // --- Wizarr ---

    /// <summary>Gets or sets the address at which Jellyfin reaches Wizarr's API, e.g. http://wizarr:5690.</summary>
    public string WizarrUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the Wizarr API key (Wizarr: Settings, API keys).</summary>
    public string WizarrApiKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the address users open in their browser. Empty means <see cref="WizarrUrl"/>.</summary>
    public string WizarrPublicUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of this Jellyfin server in Wizarr (not Jellyfin's own server name).
    /// Needed only when Wizarr manages more than one Jellyfin.
    /// </summary>
    public string WizarrServerName { get; set; } = string.Empty;

    // --- E-mail ---

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    /// <summary>Gets or sets a value indicating whether to upgrade the connection with STARTTLS.</summary>
    public bool SmtpStartTls { get; set; } = true;

    public string SmtpUsername { get; set; } = string.Empty;

    public string SmtpPassword { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = string.Empty;

    public string EmailSubject { get; set; } = DefaultEmailSubject;

    public string EmailBody { get; set; } = DefaultEmailBody;

    // --- Behaviour ---

    /// <summary>Gets or sets the text every client shows after "Forgot password".</summary>
    public string ConfirmationMessage { get; set; } = DefaultConfirmationMessage;

    /// <summary>Gets or sets a value indicating whether requests from outside the local network are answered.</summary>
    public bool AllowOutsideNetwork { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether administrators are kept on Jellyfin's PIN reset.</summary>
    public bool ExcludeAdministrators { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether new Jellyfin users get this reset provider.</summary>
    public bool AssignToNewUsers { get; set; }

    /// <summary>Gets or sets the minimum time between two e-mails to the same user.</summary>
    public int UserCooldownMinutes { get; set; } = 15;

    /// <summary>Gets or sets the cap on e-mails per rolling hour, across all users.</summary>
    public int MaxEmailsPerHour { get; set; } = 20;
}
