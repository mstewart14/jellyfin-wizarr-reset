namespace Jellyfin.Plugin.WizarrReset.Configuration;

/// <summary>Gives services the current configuration, so they never hold a stale copy.</summary>
public interface IPluginSettings
{
    PluginConfiguration Current { get; }
}

/// <summary>Reads the live configuration of the loaded plugin.</summary>
internal sealed class PluginSettings : IPluginSettings
{
    public PluginConfiguration Current => Plugin.Instance?.Configuration ?? new PluginConfiguration();
}
