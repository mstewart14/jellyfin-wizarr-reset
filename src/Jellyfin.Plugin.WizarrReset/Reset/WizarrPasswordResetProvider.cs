using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WizarrReset.Configuration;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Model.Users;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WizarrReset.Reset;

/// <summary>
/// Jellyfin's hook for "Forgot password", used for each user whose reset provider is set to this one.
/// It only queues the work and answers at once with the same text, whatever happens next.
/// </summary>
public sealed partial class WizarrPasswordResetProvider : IPasswordResetProvider
{
    private readonly IResetQueue _queue;
    private readonly IPluginSettings _settings;
    private readonly ILogger<WizarrPasswordResetProvider> _logger;

    public WizarrPasswordResetProvider(IResetQueue queue, IPluginSettings settings, ILogger<WizarrPasswordResetProvider> logger)
    {
        _queue = queue;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Gets the id Jellyfin stores on each user: the full type name. Never rename this class.</summary>
    public static string ProviderId => typeof(WizarrPasswordResetProvider).FullName!;

    public string Name => "Wizarr (e-mailed reset link)";

    public bool IsEnabled => true;

    public Task<ForgotPasswordResult> StartForgotPasswordProcess(User? user, string enteredUsername, bool isInNetwork)
    {
        var config = _settings.Current;
        if (user is null)
        {
            // Jellyfin sends unknown names to its own provider; nothing to do here.
        }
        else if (!isInNetwork && !config.AllowOutsideNetwork)
        {
            LogOutsideNetwork(user.Username);
        }
        else if (config.ExcludeAdministrators && user.HasPermission(PermissionKind.IsAdministrator))
        {
            LogAdministrator(user.Username);
        }
        else if (!_queue.TryEnqueue(new ResetRequest(user.Id, user.Username)))
        {
            LogQueueFull(user.Username);
        }

        return Task.FromResult(new ForgotPasswordResult
        {
            Action = ForgotPasswordAction.PinCode,
            PinFile = ConfirmationText(config.ConfirmationMessage),
            PinExpirationDate = null,
        });
    }

    /// <summary>This provider hands out no PINs, so no PIN is ever valid here.</summary>
    public Task<PinRedeemResult> RedeemPasswordResetPin(string pin) => Task.FromResult(new PinRedeemResult());

    /// <summary>
    /// The web client puts this text into its dialog as HTML; angle brackets are removed so the
    /// setting cannot carry markup to the login page.
    /// </summary>
    internal static string ConfirmationText(string? message)
    {
        var text = string.IsNullOrWhiteSpace(message) ? PluginConfiguration.DefaultConfirmationMessage : message;
        return text.Replace("<", string.Empty, StringComparison.Ordinal).Replace(">", string.Empty, StringComparison.Ordinal).Trim();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Wizarr reset for {User} refused: request came from outside the local network.")]
    private partial void LogOutsideNetwork(string user);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} refused: administrators are excluded. Use Jellyfin's PIN reset.")]
    private partial void LogAdministrator(string user);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} dropped: too many requests queued.")]
    private partial void LogQueueFull(string user);
}
