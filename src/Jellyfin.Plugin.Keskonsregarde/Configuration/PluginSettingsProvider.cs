using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Configuration;

/// <summary>Reads the settings from the plugin instance, so that changes apply without a restart.</summary>
public sealed class PluginSettingsProvider : ISettingsProvider
{
    /// <inheritdoc />
    public PluginSettings Current
        => Plugin.Instance is { } plugin ? ConfigurationMapper.ToSettings(plugin.Configuration, plugin.VideoFolder) : new PluginSettings();
}
