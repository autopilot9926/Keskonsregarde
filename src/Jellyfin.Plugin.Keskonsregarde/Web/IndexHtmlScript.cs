using System;

namespace Jellyfin.Plugin.Keskonsregarde.Web;

/// <summary>The script tag of the quiz, and how it goes into the Web client's index.html.</summary>
public static class IndexHtmlScript
{
    private const string Marker = "Keskonsregarde/web/quiz.js";

    // Relative to /web/, so a base URL works too. The version makes browsers drop the old script after an update.
    private static readonly string _tag =
        $"<script src=\"../{Marker}?v={typeof(IndexHtmlScript).Assembly.GetName().Version}\" defer></script>";

    /// <summary>Adds the tag before the closing body tag, unless the page already has it.</summary>
    /// <param name="html">The page.</param>
    /// <returns>The page with the tag.</returns>
    public static string AddTo(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return end < 0 || html.Contains(Marker, StringComparison.OrdinalIgnoreCase) ? html : html.Insert(end, _tag);
    }
}
