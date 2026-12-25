using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Email;
using Jellyfin.Plugin.WizarrReset.Wizarr;
using MediaBrowser.Controller;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WizarrReset.Api;

/// <summary>The result of a check, worded for the admin.</summary>
public sealed record CheckResult(bool Ok, string Message);

public sealed record WizarrCheckRequest([MaxLength(256)] string? Username);

public sealed record EmailCheckRequest([Required, MaxLength(320)] string To);

/// <summary>
/// Buttons on the settings page. Administrators only. Answers never contain reset codes,
/// API keys or full e-mail addresses.
/// </summary>
[ApiController]
[Route("WizarrReset")]
[Authorize(Policy = "RequiresElevation")]
[Produces("application/json")]
public sealed class WizarrResetController : ControllerBase
{
    private readonly IPluginSettings _settings;
    private readonly IWizarrClient _wizarr;
    private readonly IMailSender _mail;
    private readonly IServerApplicationHost _server;

    public WizarrResetController(
        IPluginSettings settings,
        IWizarrClient wizarr,
        IMailSender mail,
        IServerApplicationHost server)
    {
        _settings = settings;
        _wizarr = wizarr;
        _mail = mail;
        _server = server;
    }

    /// <summary>Checks the saved Wizarr settings, and optionally that a user would get an e-mail.</summary>
    [HttpPost("Check/Wizarr")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckResult>> CheckWizarr([FromBody] WizarrCheckRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var config = _settings.Current;
        var problems = ConfigurationValidator.WizarrProblems(config);
        if (problems.Count > 0)
        {
            return new CheckResult(false, string.Join(" ", problems));
        }

        try
        {
            var servers = await _wizarr.JellyfinServerNamesAsync(config, ct).ConfigureAwait(false);
            if (ConfigurationValidator.ServerNameProblem(config.WizarrServerName, servers) is { } serverProblem)
            {
                return new CheckResult(false, "Wizarr answered and accepted the API key, but: " + serverProblem);
            }

            if (string.IsNullOrWhiteSpace(request.Username))
            {
                var server = string.IsNullOrWhiteSpace(config.WizarrServerName) ? servers[0] : config.WizarrServerName.Trim();
                return new CheckResult(true, "Wizarr answered and accepted the API key. Jellyfin server in Wizarr: \"" + server + "\".");
            }

            var lookup = await _wizarr.FindAccountAsync(config, request.Username.Trim(), ct).ConfigureAwait(false);
            return lookup.Status switch
            {
                LookupStatus.Found => new CheckResult(true, $"Found. A reset link would go to {EmailMask.Mask(lookup.Account!.Email)}."),
                LookupStatus.NoEmail => new CheckResult(false, "Wizarr has this Jellyfin user but no valid e-mail address for them."),
                LookupStatus.Ambiguous => new CheckResult(false, "Wizarr has this user on more than one Jellyfin server. Set \"Server name in Wizarr\"."),
                LookupStatus.OtherServer => new CheckResult(false, "Wizarr has this user, but not on the server named in \"Server name in Wizarr\"."),
                _ => new CheckResult(false, "Wizarr has no Jellyfin user with exactly this name (the match is case-sensitive). If the account is new, sync users in Wizarr."),
            };
        }
        catch (WizarrException ex)
        {
            return new CheckResult(false, ex.Message);
        }
    }

    /// <summary>Sends a test e-mail with the saved SMTP settings.</summary>
    [HttpPost("Check/Email")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<CheckResult>> CheckEmail([FromBody] EmailCheckRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var config = _settings.Current;
        var problems = ConfigurationValidator.EmailProblems(config);
        if (problems.Count > 0)
        {
            return new CheckResult(false, string.Join(" ", problems));
        }

        if (!MailAddress.TryCreate(request.To, out var to))
        {
            return new CheckResult(false, "The test address is not a valid e-mail address.");
        }

        try
        {
            await _mail.SendAsync(config, to, ResetEmail.Test(_server.FriendlyName), ct).ConfigureAwait(false);
            return new CheckResult(true, "Sent. Check the inbox (and the spam folder).");
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or OperationCanceledException)
        {
            var reason = ex is OperationCanceledException ? "the SMTP server did not answer in time." : ex.Message;
            var hint = string.IsNullOrWhiteSpace(config.SmtpUsername)
                ? " No SMTP username is saved, so no login was sent; hosted mail usually needs one (often the full address)."
                : string.Empty;
            return new CheckResult(false, "Sending failed: " + reason + hint);
        }
    }
}
