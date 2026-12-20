using MediaBrowser.Controller.Dto;

namespace Jellyfin.Plugin.Keskonsregarde.Compat;

/// <summary>
/// What depends on the version of Jellyfin. One build is made per generation: 10.10 (net8.0), 10.11 (net9.0) and
/// 12.x (net10.0), each compiled against the oldest release of its generation.
/// <list type="bullet">
/// <item>10.10 only loads the fields of an item that the query asks for, and leaves the others empty without a word:
/// genres, synopsis, rating or width would be missing, and every mood with them.</item>
/// <item>The session, library and plugin APIs used here are the same from 10.10 to 12.4.</item>
/// </list>
/// </summary>
internal static class JellyfinCompat
{
    /// <summary>Creates the options of a query that reads movies with everything a draw looks at.</summary>
    /// <param name="withImages">Whether the poster is needed.</param>
    /// <returns>The options.</returns>
    public static DtoOptions MovieFields(bool withImages)
        => new(true) { EnableImages = withImages, EnableUserData = false };
}
