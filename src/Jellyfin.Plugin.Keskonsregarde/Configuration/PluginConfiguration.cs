using System;
using Jellyfin.Plugin.Keskonsregarde.Core;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Keskonsregarde.Configuration;

#pragma warning disable CA1819 // The XML serializer of Jellyfin works with arrays.

/// <summary>Settings as stored by Jellyfin. The rest of the plugin uses <see cref="PluginSettings"/>.</summary>
public sealed class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets a value indicating whether the default draws were created.</summary>
    public bool Initialized { get; set; }

    /// <summary>Gets or sets a value indicating whether the Web button is shown.</summary>
    public bool EnableWebButton { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether trigger videos are active.</summary>
    public bool EnableTriggers { get; set; }

    /// <summary>Gets or sets the minimum time between two draws on the same session, in seconds.</summary>
    public int CooldownSeconds { get; set; } = 5;

    /// <summary>Gets or sets the delay before the movie starts, in milliseconds.</summary>
    public int PlayDelayMs { get; set; } = 1500;

    /// <summary>Gets or sets a value indicating whether the chosen title is displayed on the device.</summary>
    public bool ShowTvMessage { get; set; } = true;

    /// <summary>Gets or sets the message, with its {title} and {year} placeholders.</summary>
    public string TvMessageTemplate { get; set; } = "🎬 {title} ({year})";

    /// <summary>Gets or sets the message displayed when no movie matches.</summary>
    public string NoMatchMessage { get; set; } = string.Empty;

    /// <summary>Gets or sets the trigger profiles.</summary>
    public TriggerProfileConfiguration[] Profiles { get; set; } = [];
}

/// <summary>A trigger profile as stored by Jellyfin.</summary>
public sealed class TriggerProfileConfiguration
{
    /// <summary>Gets or sets the profile identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the profile is active.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets the library identifier of an existing video; empty to let the plugin create one.</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets the path of an existing video; empty to let the plugin create one.</summary>
    public string VideoPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the wanted watch status.</summary>
    public WatchStatus WatchStatus { get; set; }

    /// <summary>Gets or sets the wanted running time.</summary>
    public DurationFilter Duration { get; set; }

    /// <summary>Gets or sets the wanted mood.</summary>
    public Mood Mood { get; set; }

    /// <summary>Gets or sets the explicit genres.</summary>
    public string[] Genres { get; set; } = [];

    /// <summary>Gets or sets the earliest year.</summary>
    public int? MinYear { get; set; }

    /// <summary>Gets or sets the latest year.</summary>
    public int? MaxYear { get; set; }

    /// <summary>Gets or sets the minimum community rating.</summary>
    public double? MinCommunityRating { get; set; }
}
