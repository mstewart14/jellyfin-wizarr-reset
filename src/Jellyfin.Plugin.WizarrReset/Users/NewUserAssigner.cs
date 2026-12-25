using Jellyfin.Data;
using Jellyfin.Data.Events.Users;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Reset;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WizarrReset.Users;

/// <summary>
/// Gives new users this reset provider when the admin asked for it. Jellyfin awaits this before the
/// create-user call returns, so Wizarr's following policy update (read, change, write) keeps it.
/// </summary>
/// <remarks>
/// Existing users are switched from the settings page through Jellyfin's REST API: listing users from
/// C# is an API that Jellyfin changed between 10.11 patch releases.
/// </remarks>
internal sealed partial class NewUserAssigner(
    IUserManager userManager,
    IPluginSettings settings,
    ILogger<NewUserAssigner> logger) : IEventConsumer<UserCreatedEventArgs>
{
    public async Task OnEvent(UserCreatedEventArgs eventArgs)
    {
        ArgumentNullException.ThrowIfNull(eventArgs);
        var user = eventArgs.Argument;
        var config = settings.Current;
        if (!config.AssignToNewUsers
            || (config.ExcludeAdministrators && user.HasPermission(PermissionKind.IsAdministrator)))
        {
            return;
        }

        user.PasswordResetProviderId = WizarrPasswordResetProvider.ProviderId;
        await userManager.UpdateUserAsync(user).ConfigureAwait(false);
        LogAssigned(user.Username);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "New user {User} gets the Wizarr password reset.")]
    private partial void LogAssigned(string user);
}
