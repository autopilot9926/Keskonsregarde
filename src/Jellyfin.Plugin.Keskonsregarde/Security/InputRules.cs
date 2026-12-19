using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Security;

/// <summary>Every bound and validation rule applied to data coming from outside.</summary>
public static class InputRules
{
    /// <summary>Most movies returned by one request.</summary>
    public const int MaxCount = 10;

    /// <summary>Most genres in one request.</summary>
    public const int MaxGenres = 20;

    /// <summary>Longest genre name.</summary>
    public const int MaxGenreLength = 64;

    /// <summary>Longest profile name.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Longest on-screen message.</summary>
    public const int MaxMessageLength = 200;

    /// <summary>Longest trigger video path.</summary>
    public const int MaxPathLength = 1024;

    /// <summary>Most trigger profiles.</summary>
    public const int MaxProfiles = 50;

    /// <summary>Earliest accepted year.</summary>
    public const int MinYear = 1870;

    /// <summary>Latest accepted year.</summary>
    public const int MaxYear = 2200;

    /// <summary>Shortest cooldown, in seconds. Protects the server from playback loops.</summary>
    public const int MinCooldownSeconds = 3;

    /// <summary>Longest cooldown, in seconds.</summary>
    public const int MaxCooldownSeconds = 300;

    /// <summary>Longest delay before the movie starts, in milliseconds.</summary>
    public const int MaxPlayDelayMs = 10_000;

    private static readonly string[] _videoExtensions = [".mp4", ".m4v", ".mkv", ".webm", ".mov", ".avi", ".ts"];

    /// <summary>Validates selection criteria.</summary>
    /// <param name="criteria">The criteria.</param>
    /// <returns>The problems found; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(SelectionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        var errors = new List<string>();

        // JSON enums may also be sent as arbitrary integers.
        if (!Enum.IsDefined(criteria.WatchStatus))
        {
            errors.Add("WatchStatus is unknown.");
        }

        if (!Enum.IsDefined(criteria.Duration))
        {
            errors.Add("Duration is unknown.");
        }

        if (!Enum.IsDefined(criteria.Mood))
        {
            errors.Add("Mood is unknown.");
        }

        if (criteria.Genres.Count > MaxGenres)
        {
            errors.Add($"At most {MaxGenres} genres are allowed.");
        }
        else if (criteria.Genres.Any(genre => !IsCleanText(genre, MaxGenreLength)))
        {
            errors.Add($"Genres must be 1 to {MaxGenreLength} characters long, without control characters.");
        }

        if (criteria.MinYear is < MinYear or > MaxYear || criteria.MaxYear is < MinYear or > MaxYear)
        {
            errors.Add($"Years must be between {MinYear} and {MaxYear}.");
        }
        else if (criteria.MinYear > criteria.MaxYear)
        {
            errors.Add("MinYear must not be greater than MaxYear.");
        }

        if (criteria.MinCommunityRating is { } rating && rating is not (>= 0 and <= 10))
        {
            errors.Add("MinCommunityRating must be between 0 and 10.");
        }

        return errors;
    }

    /// <summary>Validates a number of results.</summary>
    /// <param name="count">The number of results.</param>
    /// <returns>True when between 1 and <see cref="MaxCount"/>.</returns>
    public static bool IsValidCount(int count) => count is >= 1 and <= MaxCount;

    /// <summary>Validates a one-line text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="maxLength">The maximum length.</param>
    /// <returns>True when not blank, short enough and free of control characters.</returns>
    public static bool IsCleanText(string? text, int maxLength)
        => !string.IsNullOrWhiteSpace(text) && text.Length <= maxLength && !text.Any(char.IsControl);

    /// <summary>
    /// Validates the path of a trigger video. The plugin only compares this path with those already known
    /// by the library and never opens it, but traversal sequences are still rejected.
    /// </summary>
    /// <param name="path">The path, in Unix or Windows form.</param>
    /// <returns>True when absolute, free of relative segments, and designating a video.</returns>
    public static bool IsSafeVideoPath(string? path)
    {
        if (!IsCleanText(path, MaxPathLength))
        {
            return false;
        }

        // Checked by hand because Path.* depends on the server OS, while the format must not.
        var normalized = NormalizePath(path!);
        var isRooted = normalized[0] == '/'
            || (normalized.Length > 2 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':' && normalized[2] == '/');

        return isRooted
            && !normalized.Split('/').Any(segment => segment is "." or "..")
            && _videoExtensions.Any(extension => normalized.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Gets a path with forward slashes only.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The normalized path.</returns>
    public static string NormalizePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Trim().Replace('\\', '/');
    }
}
