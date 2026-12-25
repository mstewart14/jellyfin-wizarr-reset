using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Jellyfin.Plugin.WizarrReset.Configuration;

namespace Jellyfin.Plugin.WizarrReset;

/// <summary>
/// Entry point: sends Jellyfin "forgot password" requests to Wizarr as an e-mailed reset link.
/// </summary>
public sealed class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>The plugin id. Never change it: Jellyfin keys the saved configuration by it.</summary>
    public static readonly Guid PluginId = new("544ce727-0fa1-4fb2-b67a-e8cd0ef0def7");

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>Gets the loaded plugin. Services read it through <see cref="IPluginSettings"/>.</summary>
    internal static Plugin? Instance { get; private set; }

    public override string Name => "Wizarr Password Reset";

    public override Guid Id => PluginId;

    public override string Description =>
        "Answers Jellyfin's \"Forgot password\" with a Wizarr reset link sent by e-mail.";

    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new PluginPageInfo
        {
            Name = "WizarrReset",
            EmbeddedResourcePath = $"{GetType().Namespace}.Configuration.configPage.html",
        },
    ];
}
