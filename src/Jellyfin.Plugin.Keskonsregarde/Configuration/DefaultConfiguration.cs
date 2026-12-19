using System;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Configuration;

/// <summary>Ready-to-use draws, in the language of the server.</summary>
public static class DefaultConfiguration
{
    /// <summary>Fills a configuration that was never used.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="culture">The language of the server, such as "fr" or "en-US".</param>
    /// <returns>True when something changed.</returns>
    public static bool Apply(PluginConfiguration configuration, string? culture)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration.Initialized)
        {
            return false;
        }

        var french = culture?.StartsWith("fr", StringComparison.OrdinalIgnoreCase) == true;
        configuration.Initialized = true;
        configuration.NoMatchMessage = french ? "Aucun film disponible." : "No movie available.";
        configuration.Profiles =
        [
            Create(french ? "Surprise" : "Surprise me"),
            Create(french ? "Soirée rapide" : "Quick evening", duration: DurationFilter.Short),
            Create(french ? "Se vider la tête" : "Unwind", Mood.Unwind),
            Create(french ? "Frisson" : "Thrills", Mood.Thrill),
            Create(french ? "Claque visuelle" : "Spectacle", Mood.Spectacle),
            Create(french ? "Réfléchir" : "Food for thought", Mood.Think)
        ];
        return true;
    }

    private static TriggerProfileConfiguration Create(string name, Mood mood = Mood.Any, DurationFilter duration = DurationFilter.Any)
        => new() { Id = Guid.NewGuid(), Name = name, Mood = mood, Duration = duration };
}
