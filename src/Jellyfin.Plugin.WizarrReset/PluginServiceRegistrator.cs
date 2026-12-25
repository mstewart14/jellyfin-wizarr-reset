using Jellyfin.Data.Events.Users;
using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Email;
using Jellyfin.Plugin.WizarrReset.Reset;
using Jellyfin.Plugin.WizarrReset.Users;
using Jellyfin.Plugin.WizarrReset.Wizarr;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Jellyfin.Plugin.WizarrReset;

/// <summary>Wires the plugin into Jellyfin. Everything it adds is listed here.</summary>
public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IPluginSettings, PluginSettings>();
        serviceCollection.TryAddSingleton(TimeProvider.System);
        serviceCollection.AddSingleton<ResetThrottle>();
        serviceCollection.AddSingleton<IResetQueue, ResetQueue>();
        serviceCollection.AddSingleton<IMailSender, SmtpMailSender>();
        serviceCollection.AddSingleton<IResetProcessor, ResetProcessor>();
        serviceCollection.AddHostedService<ResetWorker>();

        // The API key is a custom header, which .NET would carry along on a redirect: never follow one.
        serviceCollection.AddHttpClient<IWizarrClient, WizarrClient>(WizarrClient.HttpClientName, client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.MaxResponseContentBufferSize = 1024 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5), // the worker keeps one client: still follow DNS changes
            });

        serviceCollection.AddSingleton<IPasswordResetProvider, WizarrPasswordResetProvider>();
        serviceCollection.AddScoped<IEventConsumer<UserCreatedEventArgs>, NewUserAssigner>();
    }
}
