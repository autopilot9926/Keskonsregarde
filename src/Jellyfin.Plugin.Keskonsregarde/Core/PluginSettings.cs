using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Keskonsregarde.Security;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>Immutable, validated snapshot of the plugin settings.</summary>
public sealed record PluginSettings
{
    /// <summary>Gets a value indicating whether the Web button is shown.</summary>
    public bool WebButtonEnabled { get; init; } = true;

    /// <summary>Gets a value indicating whether trigger videos are active.</summary>
    public bool TriggersEnabled { get; init; }

    /// <summary>Gets the minimum time between two draws on the same session.</summary>
    public TimeSpan Cooldown { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the time left to the player to settle before the movie is sent.</summary>
    public TimeSpan PlayDelay { get; init; } = TimeSpan.FromMilliseconds(1500);

    /// <summary>Gets a value indicating whether the chosen title is displayed on the device.</summary>
    public bool ShowMessage { get; init; } = true;

    /// <summary>Gets the message, with its {title} and {year} placeholders.</summary>
    public string MessageTemplate { get; init; } = "{title} ({year})";

    /// <summary>Gets the message displayed when no movie matches.</summary>
    public string NoMatchMessage { get; init; } = string.Empty;

    /// <summary>Gets the folder of the videos created by the plugin.</summary>
    public string VideoFolder { get; init; } = string.Empty;

    /// <summary>Gets the trigger profiles, including the disabled ones.</summary>
    public IReadOnlyList<TriggerProfile> Profiles { get; init; } = [];
}

/// <summary>Links a dummy video to selection criteria.</summary>
public sealed record TriggerProfile
{
    /// <summary>Gets the profile identifier.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the display name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the profile is active.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets a value indicating whether the plugin creates the video itself.</summary>
    public bool HasOwnVideo { get; init; }

    /// <summary>Gets the library identifier of the video, if known.</summary>
    public Guid? ItemId { get; init; }

    /// <summary>Gets the path of the video, if known.</summary>
    public string? VideoPath { get; init; }

    /// <summary>Gets the selection criteria.</summary>
    public SelectionCriteria Criteria { get; init; } = SelectionCriteria.Everything;

    /// <summary>Tells whether a library item is the video of this profile.</summary>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="path">The item path.</param>
    /// <returns>True when it matches by identifier or by path.</returns>
    public bool Matches(Guid itemId, string? path)
    {
        if (ItemId is { } id && id == itemId)
        {
            return true;
        }

        return !string.IsNullOrEmpty(VideoPath)
            && !string.IsNullOrEmpty(path)
            && string.Equals(
                InputRules.NormalizePath(VideoPath),
                InputRules.NormalizePath(path),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
