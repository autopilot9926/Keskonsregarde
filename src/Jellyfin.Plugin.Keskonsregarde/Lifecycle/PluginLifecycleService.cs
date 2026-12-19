using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Services;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Model.Plugins;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Keskonsregarde.Lifecycle;

/// <summary>Prepares the plugin on first start, applies each saved change, and cleans up on uninstall.</summary>
public sealed partial class PluginLifecycleService : IHostedService
{
    private readonly TriggerVideoService _videos;
    private readonly ISettingsProvider _settings;
    private readonly IServerConfigurationManager _server;
    private readonly ILogger<PluginLifecycleService> _logger;

    /// <summary>Initializes a new instance of the <see cref="PluginLifecycleService"/> class.</summary>
    /// <param name="videos">The trigger videos.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="server">The server configuration.</param>
    /// <param name="logger">The logger.</param>
    public PluginLifecycleService(
        TriggerVideoService videos,
        ISettingsProvider settings,
        IServerConfigurationManager server,
        ILogger<PluginLifecycleService> logger)
    {
        _videos = videos;
        _settings = settings;
        _server = server;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Plugin.Instance is not { } plugin)
        {
            return Task.CompletedTask;
        }

        try
        {
            if (DefaultConfiguration.Apply(plugin.Configuration, _server.Configuration.UICulture))
            {
                plugin.SaveConfiguration();
            }
        }
#pragma warning disable CA1031 // An exception here would prevent Jellyfin itself from starting.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogNotSaved(ex);
        }

        plugin.ConfigurationChanged += OnConfigurationChanged;
        plugin.Uninstalling = () => UninstallAsync(plugin);

        // In the background: the server must not wait for it.
        _ = Task.Run(() => SyncAsync(manageLibrary: false), CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged -= OnConfigurationChanged;
        }

        return Task.CompletedTask;
    }

    private async Task UninstallAsync(Plugin plugin)
    {
        // Jellyfin keeps the settings: after a reinstallation, the box must match the missing library.
        plugin.Configuration.EnableTriggers = false;
        plugin.SaveConfiguration();
        await _videos.UninstallAsync(plugin.VideoFolder).ConfigureAwait(false);
    }

    private void OnConfigurationChanged(object? sender, BasePluginConfiguration configuration)
        => _ = Task.Run(() => SyncAsync(manageLibrary: true));

    private async Task SyncAsync(bool manageLibrary)
    {
        try
        {
            await _videos.SyncAsync(_settings.Current, manageLibrary).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Without the videos, the rest of the plugin must keep working.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailure(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The default settings could not be saved")]
    private partial void LogNotSaved(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The library of trigger videos could not be updated")]
    private partial void LogFailure(Exception exception);
}
