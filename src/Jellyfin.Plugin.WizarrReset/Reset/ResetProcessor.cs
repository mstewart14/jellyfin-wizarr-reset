using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Email;
using Jellyfin.Plugin.WizarrReset.Wizarr;
using MediaBrowser.Controller;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WizarrReset.Reset;

internal interface IResetProcessor
{
    Task ProcessAsync(ResetRequest request, CancellationToken ct);
}

/// <summary>
/// Turns one request into one e-mail: throttle, find the Wizarr account, create a token, send the link.
/// It logs who and why, never the code or the link.
/// </summary>
internal sealed partial class ResetProcessor(
    IPluginSettings settings,
    IWizarrClient wizarr,
    IMailSender mail,
    ResetThrottle throttle,
    IServerApplicationHost server,
    ILogger<ResetProcessor> logger) : IResetProcessor
{
    public async Task ProcessAsync(ResetRequest request, CancellationToken ct)
    {
        var config = settings.Current;
        var problems = ConfigurationValidator.AllProblems(config);
        if (problems.Count > 0)
        {
            LogNotConfigured(request.Username, string.Join(" ", problems));
            return;
        }

        var cooldownMinutes = Math.Max(1, config.UserCooldownMinutes);
        var maxPerHour = Math.Max(1, config.MaxEmailsPerHour);
        var decision = throttle.TryAcquire(request.UserId, TimeSpan.FromMinutes(cooldownMinutes), maxPerHour);
        if (!decision.IsAllowed)
        {
            var retryMinutes = (int)Math.Ceiling(decision.RetryAfter.TotalMinutes);
            if (decision.Limit == ThrottleLimit.UserCooldown)
            {
                LogUserCooldown(request.Username, cooldownMinutes, retryMinutes);
            }
            else
            {
                LogHourlyCap(request.Username, maxPerHour, retryMinutes);
            }

            return;
        }

        var lookup = await wizarr.FindAccountAsync(config, request.Username, ct).ConfigureAwait(false);
        if (lookup.Account is not { } account)
        {
            switch (lookup.Status)
            {
                case LookupStatus.NoEmail:
                    LogNoEmail(request.Username);
                    break;
                case LookupStatus.Ambiguous:
                    LogAmbiguous(request.Username);
                    break;
                case LookupStatus.OtherServer:
                    LogOtherServer(request.Username, config.WizarrServerName.Trim());
                    break;
                default:
                    LogNotFound(request.Username);
                    break;
            }

            return;
        }

        var token = await wizarr.CreateResetTokenAsync(config, account.Id, ct).ConfigureAwait(false);
        var link = new Uri(ConfigurationValidator.PublicBaseUrl(config), "reset/" + Uri.EscapeDataString(token.Code));
        var content = ResetEmail.Compose(
            config.EmailSubject,
            config.EmailBody,
            request.Username,
            server.FriendlyName,
            link,
            token.ExpiresAt);

        await mail.SendAsync(config, account.Email, content, ct).ConfigureAwait(false);
        LogSent(request.Username, EmailMask.Mask(account.Email));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: the plugin is not configured. {Problems}")]
    private partial void LogNotConfigured(string user, string problems);

    [LoggerMessage(Level = LogLevel.Information, Message = "Wizarr reset for {User} skipped: per-user cooldown, one request per {CooldownMinutes} min (failed attempts count). Next one allowed in {RetryMinutes} min.")]
    private partial void LogUserCooldown(string user, int cooldownMinutes, int retryMinutes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: hourly cap of {MaxPerHour} reset requests reached. Next one allowed in {RetryMinutes} min.")]
    private partial void LogHourlyCap(string user, int maxPerHour, int retryMinutes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: Wizarr has no Jellyfin account with exactly this name (case-sensitive). If the account is new, sync users in Wizarr.")]
    private partial void LogNotFound(string user);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: Wizarr has this user, but on no server named \"{ServerName}\". Fix \"Wizarr server name\"; Check Wizarr lists the names.")]
    private partial void LogOtherServer(string user, string serverName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: Wizarr has no valid e-mail address for this account.")]
    private partial void LogNoEmail(string user);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wizarr reset for {User} skipped: Wizarr has this user on more than one Jellyfin server. Set \"Wizarr server name\".")]
    private partial void LogAmbiguous(string user);

    [LoggerMessage(Level = LogLevel.Information, Message = "Wizarr reset link for {User} sent to {Email}.")]
    private partial void LogSent(string user, string email);
}
