using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Acornima;
using Xunit;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

/// <summary>A typo or an unsafe construct in a shipped script fails the build instead of a browser.</summary>
public sealed class EmbeddedScriptTests
{
    [Fact]
    public void TheQuizParsesAndNeverWritesHtml() => Check(Read(".Web.keskonsregarde.js"));

    [Fact]
    public void TheDashboardPageParsesAndNeverWritesHtml()
    {
        var html = Read(".Web.configPage.html");
        var script = Regex.Match(html, "<script[^>]*>(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        Check(script);

        // Jellyfin would replace it when serving the page.
        Assert.DoesNotContain("${", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryTextOfTheDashboardPageIsTranslated()
    {
        var html = Read(".Web.configPage.html");
        var keys = Regex.Matches(html, "data-(?:t|label|title)=\"(\\w+)\"").Select(match => match.Groups[1].Value)
            .Concat(Regex.Matches(html, @"\bt\('(\w+)'\)").Select(match => match.Groups[1].Value))
            .Distinct();

        var english = html.IndexOf("                en: {", StringComparison.Ordinal);
        Assert.True(english > 0);
        Assert.All(keys, key =>
        {
            Assert.Matches($"\\b{key}: '", html[..english]);
            Assert.Matches($"\\b{key}: '", html[english..]);
        });
    }

    private static void Check(string script)
    {
        new Parser(new ParserOptions { EcmaVersion = EcmaVersion.ES2022 }).ParseScript(script);
        Assert.DoesNotMatch(@"\.(innerHTML|outerHTML)\s*=|insertAdjacentHTML|document\.write|\beval\(", script);
    }

    private static string Read(string suffix)
    {
        var assembly = typeof(Plugin).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            assembly.GetManifestResourceNames().Single(name => name.EndsWith(suffix, StringComparison.Ordinal)))!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
