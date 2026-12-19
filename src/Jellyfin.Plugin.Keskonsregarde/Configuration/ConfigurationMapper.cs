using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Jellyfin.Plugin.Keskonsregarde.Services;

namespace Jellyfin.Plugin.Keskonsregarde.Configuration;

/// <summary>Validates the stored configuration and turns it into <see cref="PluginSettings"/>.</summary>
public static class ConfigurationMapper
{
    /// <summary>Validates a configuration before it is saved.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(PluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var errors = new List<string>();

        if (configuration.CooldownSeconds is < InputRules.MinCooldownSeconds or > InputRules.MaxCooldownSeconds)
        {
            errors.Add($"CooldownSeconds must be between {InputRules.MinCooldownSeconds} and {InputRules.MaxCooldownSeconds}.");
        }

        if (configuration.PlayDelayMs is < 0 or > InputRules.MaxPlayDelayMs)
        {
            errors.Add($"PlayDelayMs must be between 0 and {InputRules.MaxPlayDelayMs}.");
        }

        if (!IsValidMessage(configuration.TvMessageTemplate) || !IsValidMessage(configuration.NoMatchMessage))
        {
            errors.Add($"Messages must not exceed {InputRules.MaxMessageLength} characters, without control characters.");
        }

        var profiles = configuration.Profiles ?? [];
        if (profiles.Length > InputRules.MaxProfiles)
        {
            errors.Add($"At most {InputRules.MaxProfiles} profiles are allowed.");
            return errors;
        }

        if (profiles.Select(profile => profile.Id).Distinct().Count() != profiles.Length)
        {
            errors.Add("Profile identifiers must be unique.");
        }

        errors.AddRange(profiles.SelectMany(Validate));
        return errors;
    }

    /// <summary>Validates a profile.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(TriggerProfileConfiguration profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>(InputRules.Validate(ToCriteria(profile)));

        if (!InputRules.IsCleanText(profile.Name, InputRules.MaxNameLength))
        {
            errors.Add($"Profile names must be 1 to {InputRules.MaxNameLength} characters long.");
        }

        var hasItemId = !string.IsNullOrWhiteSpace(profile.ItemId);
        var hasPath = !string.IsNullOrWhiteSpace(profile.VideoPath);

        if (hasItemId && ParseItemId(profile.ItemId) is null)
        {
            errors.Add("ItemId is not a valid identifier.");
        }

        if (hasPath && !InputRules.IsSafeVideoPath(profile.VideoPath))
        {
            errors.Add("VideoPath must be an absolute path to a video, without '..'.");
        }

        if (profile.Id == Guid.Empty)
        {
            errors.Add("Profiles need an identifier.");
        }

        return errors;
    }

    /// <summary>Builds the settings used at run time.</summary>
    /// <param name="configuration">The configuration, which may have been edited by hand.</param>
    /// <param name="videoFolder">The folder of the videos created by the plugin.</param>
    /// <returns>Settings within bounds, without the invalid profiles.</returns>
    public static PluginSettings ToSettings(PluginConfiguration configuration, string videoFolder)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new PluginSettings
        {
            VideoFolder = videoFolder,
            WebButtonEnabled = configuration.EnableWebButton,
            TriggersEnabled = configuration.EnableTriggers,
            Cooldown = TimeSpan.FromSeconds(Math.Clamp(configuration.CooldownSeconds, InputRules.MinCooldownSeconds, InputRules.MaxCooldownSeconds)),
            PlayDelay = TimeSpan.FromMilliseconds(Math.Clamp(configuration.PlayDelayMs, 0, InputRules.MaxPlayDelayMs)),
            ShowMessage = configuration.ShowTvMessage,
            MessageTemplate = configuration.TvMessageTemplate ?? string.Empty,
            NoMatchMessage = configuration.NoMatchMessage ?? string.Empty,
            Profiles = [.. (configuration.Profiles ?? [])
                .Take(InputRules.MaxProfiles)
                .Where(profile => Validate(profile).Count == 0)
                .Select(profile => ToProfile(profile, videoFolder))]
        };
    }

    /// <summary>Gets the selection criteria of a profile.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The criteria.</returns>
    public static SelectionCriteria ToCriteria(TriggerProfileConfiguration profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return new SelectionCriteria
        {
            WatchStatus = profile.WatchStatus,
            Duration = profile.Duration,
            Mood = profile.Mood,
            Genres = profile.Genres ?? [],
            MinYear = profile.MinYear,
            MaxYear = profile.MaxYear,
            MinCommunityRating = profile.MinCommunityRating
        };
    }

    private static TriggerProfile ToProfile(TriggerProfileConfiguration profile, string videoFolder)
    {
        var itemId = ParseItemId(profile.ItemId);
        var ownVideo = itemId is null && string.IsNullOrWhiteSpace(profile.VideoPath);

        return new TriggerProfile
        {
            Id = profile.Id,
            Name = profile.Name,
            Enabled = profile.Enabled,
            HasOwnVideo = ownVideo,
            ItemId = itemId,
            VideoPath = ownVideo ? TriggerVideoService.GetVideoPath(videoFolder, profile.Id) : profile.VideoPath,
            Criteria = ToCriteria(profile)
        };
    }

    private static Guid? ParseItemId(string? value)
        => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;

    private static bool IsValidMessage(string? message)
        => string.IsNullOrWhiteSpace(message) || InputRules.IsCleanText(message, InputRules.MaxMessageLength);
}
