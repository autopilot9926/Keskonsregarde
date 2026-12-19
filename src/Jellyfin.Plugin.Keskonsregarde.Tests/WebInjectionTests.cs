using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Web;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

/// <summary>The script reaches the Web client's page, once, and nothing else is touched.</summary>
public sealed class WebInjectionTests
{
    private const string Page = "<!doctype html><html><body><div>é</div></body></html>";

    [Theory]
    [InlineData("/web/")]
    [InlineData("/web/index.html")]
    [InlineData("/jellyfin/web/index.html")]
    public async Task TheServedPageLoadsTheScriptOnce(string path)
    {
        var (body, context) = await Serve(path, Page);

        Assert.Contains("<script src=\"../Keskonsregarde/web/quiz.js?v=", body, StringComparison.Ordinal);
        Assert.EndsWith("defer></script></body></html>", body, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(body), context.Response.ContentLength);
        Assert.False(context.Response.Headers.ContainsKey("ETag"));
        Assert.False(context.Request.Headers.ContainsKey("If-None-Match"));
        Assert.Equal(body, IndexHtmlScript.AddTo(body));
    }

    [Theory]
    [InlineData("/web/main.js", 200, "text/html", null)]
    [InlineData("/Items", 200, "text/html", null)]
    [InlineData("/web/index.html", 404, "text/html", null)]
    [InlineData("/web/index.html", 200, "application/json", null)]
    [InlineData("/web/index.html", 200, "text/html", "br")]
    public async Task AnythingElseIsLeftAlone(string path, int status, string type, string? encoding)
    {
        var (body, _) = await Serve(path, Page, status, type, encoding);

        Assert.Equal(Page, body);
    }

    [Fact]
    public async Task AnErrorFurtherDownIsNotHidden()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/web/";
        var original = context.Response.Body;

        await Assert.ThrowsAsync<IOException>(() => new IndexHtmlMiddleware(_ => throw new IOException()).InvokeAsync(context));
        Assert.Same(original, context.Response.Body);
    }

    private static async Task<(string Body, HttpContext Context)> Serve(
        string path, string page, int status = 200, string type = "text/html", string? encoding = null)
    {
        var context = new DefaultHttpContext();
        using var output = new MemoryStream();
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Request.Headers.IfNoneMatch = "\"x\"";
        context.Response.Body = output;

        await new IndexHtmlMiddleware(async inner =>
        {
            inner.Response.StatusCode = status;
            inner.Response.ContentType = type;
            inner.Response.Headers.ETag = "\"x\"";
            inner.Response.Headers.ContentEncoding = encoding;
            await inner.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(page));
        }).InvokeAsync(context);

        return (Encoding.UTF8.GetString(output.ToArray()), context);
    }
}
