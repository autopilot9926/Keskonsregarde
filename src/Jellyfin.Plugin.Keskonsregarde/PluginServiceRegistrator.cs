using System;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Infrastructure;
using Jellyfin.Plugin.Keskonsregarde.Lifecycle;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Jellyfin.Plugin.Keskonsregarde.Services;
using Jellyfin.Plugin.Keskonsregarde.Web;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Jellyfin.Plugin.Keskonsregarde;

/// <summary>Composition root of the plugin.</summary>
public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.TryAddSingleton(TimeProvider.System);
        serviceCollection.AddTransient<IStartupFilter, IndexHtmlStartupFilter>();

        serviceCollection.AddSingleton<IMediaRepository, JellyfinMediaRepository>();
        serviceCollection.AddSingleton<ISessionController, JellyfinSessionController>();
        serviceCollection.AddSingleton<ITriggerLibrary, JellyfinTriggerLibrary>();
        serviceCollection.AddSingleton<ISettingsProvider, PluginSettingsProvider>();

        serviceCollection.AddSingleton<ISuggestionHistory, SuggestionHistory>();
        serviceCollection.AddSingleton<IMovieSelector, MovieSelectorService>();
        serviceCollection.AddSingleton<IRequestThrottle, RequestThrottle>();
        serviceCollection.AddSingleton<CooldownTracker>();
        serviceCollection.AddSingleton<TriggerVideoService>();

        serviceCollection.AddHostedService<PluginLifecycleService>();
        serviceCollection.AddHostedService<DummyVideoTriggerService>();
    }
}
