using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.Keskonsregarde.Web;

/// <summary>
/// Adds the quiz to the Web client while Jellyfin serves index.html. Nothing is written to disk:
/// installing the plugin is enough, and removing it leaves Jellyfin exactly as it was.
/// </summary>
public sealed class IndexHtmlMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>Initializes a new instance of the <see cref="IndexHtmlMiddleware"/> class.</summary>
    /// <param name="next">The rest of the pipeline.</param>
    public IndexHtmlMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>Handles one request.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var request = context.Request;
        if (!HttpMethods.IsGet(request.Method) || !IsIndexHtml(request.Path.Value))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // A 304, a partial or a compressed answer could not be edited.
        request.Headers.Remove(HeaderNames.AcceptEncoding);
        request.Headers.Remove(HeaderNames.IfNoneMatch);
        request.Headers.Remove(HeaderNames.IfModifiedSince);
        request.Headers.Remove(HeaderNames.IfRange);
        request.Headers.Remove(HeaderNames.Range);

        var response = context.Response;
        var originalBody = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        finally
        {
            response.Body = originalBody;
        }

        var bytes = buffer.ToArray();
        if (IsEditable(response))
        {
            bytes = Encoding.UTF8.GetBytes(IndexHtmlScript.AddTo(Encoding.UTF8.GetString(bytes)));
            response.ContentLength = bytes.Length;

            // They describe the file on disk, not the page that is sent.
            response.Headers.Remove(HeaderNames.ETag);
            response.Headers.Remove(HeaderNames.LastModified);
        }

        if (bytes.Length > 0)
        {
            await originalBody.WriteAsync(bytes, context.RequestAborted).ConfigureAwait(false);
        }
    }

    private static bool IsIndexHtml(string? path)
        => path is not null
            && (path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase));

    private static bool IsEditable(HttpResponse response)
        => !response.HasStarted
            && response.StatusCode == StatusCodes.Status200OK
            && response.ContentType?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true
            && string.IsNullOrEmpty(response.Headers.ContentEncoding);
}

/// <summary>Puts <see cref="IndexHtmlMiddleware"/> in front of Jellyfin's own pipeline.</summary>
public sealed class IndexHtmlStartupFilter : IStartupFilter
{
    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseMiddleware<IndexHtmlMiddleware>();
        next(app);
    };
}
