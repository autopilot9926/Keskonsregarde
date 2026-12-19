using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Keskonsregarde;

/// <summary>Entry point of the plugin.</summary>
public sealed class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>Initializes a new instance of the <see cref="Plugin"/> class.</summary>
    /// <param name="applicationPaths">The server paths.</param>
    /// <param name="xmlSerializer">The serializer.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
        VideoFolder = Path.Combine(applicationPaths.DataPath, "keskonsregarde");
    }

    /// <summary>Gets the instance created by the server.</summary>
    public static Plugin? Instance { get; private set; }

    /// <summary>Gets the folder of the videos created by the plugin.</summary>
    public string VideoFolder { get; }

    /// <summary>Gets or sets what must be undone before the plugin goes; set by the lifecycle service.</summary>
    internal Func<Task>? Uninstalling { get; set; }

    /// <inheritdoc />
    public override string Name => "Keskonsregarde";

    /// <inheritdoc />
    public override string Description
        => "Picks a random movie to match your mood, in the browser and on TV.";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("b7d0c3f4-2e6a-4c19-9a58-5f1e8d7a3c62");

    /// <inheritdoc />
    public override void UpdateConfiguration(BasePluginConfiguration configuration)
    {
        // Called by the server's configuration endpoint, which is restricted to administrators
        // and turns ArgumentException into "400 Bad Request".
        if (configuration is PluginConfiguration typed && ConfigurationMapper.Validate(typed) is { Count: > 0 } errors)
        {
            throw new ArgumentException(string.Join(' ', errors), nameof(configuration));
        }

        base.UpdateConfiguration(configuration);
    }

    /// <inheritdoc />
    public override void OnUninstalling()
    {
        if (Uninstalling is { } uninstall)
        {
            try
            {
                Task.Run(uninstall).Wait(TimeSpan.FromSeconds(30));
            }
#pragma warning disable CA1031 // Uninstalling must go ahead regardless.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }

        base.OnUninstalling();
    }

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new PluginPageInfo
        {
            Name = Name,
            DisplayName = Name,
            EmbeddedResourcePath = $"{GetType().Namespace}.Web.configPage.html",
            EnableInMainMenu = true,
            MenuSection = "server",
            MenuIcon = "casino"
        }
    ];
}
