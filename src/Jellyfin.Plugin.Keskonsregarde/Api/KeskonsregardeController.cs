using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mime;
using System.Security.Claims;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Keskonsregarde.Api;

/// <summary>HTTP API of the plugin. Everything requires authentication unless stated otherwise.</summary>
[ApiController]
[Authorize]
[Route("Keskonsregarde")]
[Produces(MediaTypeNames.Application.Json)]
public sealed class KeskonsregardeController : ControllerBase
{
    /// <summary>Claim holding the user identifier, set by Jellyfin from the access token.</summary>
    internal const string UserIdClaim = "Jellyfin-UserId";

    private static readonly TimeSpan _maxTriggerRuntime = TimeSpan.FromMinutes(5);

    private readonly IMovieSelector _selector;
    private readonly IMediaRepository _repository;
    private readonly ISettingsProvider _settings;
    private readonly IRequestThrottle _throttle;
    private readonly ITriggerLibrary _library;

    /// <summary>Initializes a new instance of the <see cref="KeskonsregardeController"/> class.</summary>
    /// <param name="selector">The selection engine.</param>
    /// <param name="repository">The media library.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="throttle">The rate limiter.</param>
    /// <param name="library">The library of the trigger videos.</param>
    public KeskonsregardeController(
        IMovieSelector selector,
        IMediaRepository repository,
        ISettingsProvider settings,
        IRequestThrottle throttle,
        ITriggerLibrary library)
    {
        _selector = selector;
        _repository = repository;
        _settings = settings;
        _throttle = throttle;
        _library = library;
    }

    /// <summary>Draws movies for the authenticated user.</summary>
    /// <param name="request">The answers of the quiz.</param>
    /// <response code="200">The movies, best matches first.</response>
    /// <response code="400">The request is invalid.</response>
    /// <response code="403">The request targets another user, or the token has no user.</response>
    /// <response code="429">Too many requests.</response>
    /// <returns>The movies.</returns>
    [HttpPost("suggest")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public ActionResult<IReadOnlyList<SuggestedMovie>> Suggest([FromBody] SuggestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryGetUser(request.UserId, out var userId))
        {
            return Forbid();
        }

        var criteria = request.ToCriteria();
        var errors = InputRules.Validate(criteria).ToList();
        if (!InputRules.IsValidCount(request.Count))
        {
            errors.Add($"Count must be between 1 and {InputRules.MaxCount}.");
        }

        if (errors.Count > 0)
        {
            return InvalidRequest(errors);
        }

        if (!_throttle.TryAcquire(userId))
        {
            return StatusCode(StatusCodes.Status429TooManyRequests);
        }

        return ToResponse(_selector.Draw(userId, criteria, request.Count));
    }

    /// <summary>Gets the genres available to the authenticated user.</summary>
    /// <param name="userId">Optional: when present, it must be the authenticated user.</param>
    /// <response code="200">The genres.</response>
    /// <response code="403">The request targets another user, or the token has no user.</response>
    /// <returns>The genres.</returns>
    [HttpGet("genres")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<GenresResponse> GetGenres([FromQuery] Guid? userId = null)
        => TryGetUser(userId, out var currentUser)
            ? new GenresResponse(_repository.GetGenres(currentUser))
            : Forbid();

    /// <summary>Gets the settings needed by the Web client.</summary>
    /// <response code="200">The settings.</response>
    /// <returns>The settings.</returns>
    [HttpGet("settings")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<ClientSettings> GetSettings()
    {
        var settings = _settings.Current;
        return new ClientSettings(
            settings.WebButtonEnabled,
            settings.TriggersEnabled ? _library.FindId(settings.VideoFolder) : null);
    }

    /// <summary>Lists the short videos of the libraries that can be used as triggers, except those created by the plugin.</summary>
    /// <response code="200">The videos.</response>
    /// <returns>The videos.</returns>
    [HttpGet("triggers")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<TriggerVideo>> GetTriggers()
    {
        var settings = _settings.Current;
        return _repository.GetShortVideos(_maxTriggerRuntime)
            .Where(video => video.Path?.StartsWith(settings.VideoFolder, StringComparison.OrdinalIgnoreCase) != true)
            .Select(video => new TriggerVideo(
                video.Id,
                video.Name,
                video.Path,
                (int)(video.Runtime?.TotalSeconds ?? 0),
                settings.Profiles.FirstOrDefault(profile => profile.Matches(video.Id, video.Path))?.Name))
            .ToArray();
    }

    /// <summary>Simulates a profile, saved or not, with the library of the administrator. Nothing is played.</summary>
    /// <param name="profile">The profile.</param>
    /// <response code="200">The movie that was drawn, or an empty list.</response>
    /// <response code="400">The profile is invalid.</response>
    /// <response code="403">The token has no user.</response>
    /// <returns>At most one movie.</returns>
    [HttpPost("triggers/test")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<IReadOnlyList<SuggestedMovie>> TestTrigger([FromBody] TriggerProfileConfiguration profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (!TryGetUser(null, out var userId))
        {
            return Forbid();
        }

        var criteria = ConfigurationMapper.ToCriteria(profile);
        var errors = InputRules.Validate(criteria);
        return errors.Count > 0
            ? InvalidRequest(errors)
            : ToResponse(_selector.Draw(userId, criteria, 1, remember: false));
    }

    /// <summary>Serves the quiz script. Anonymous: a script tag cannot send a token, and the file holds no data.</summary>
    /// <response code="200">The script.</response>
    /// <returns>The script.</returns>
    [HttpGet("web/quiz.js")]
    [AllowAnonymous]
    [Produces("text/javascript")]
    public ActionResult GetQuizScript() => Resource("keskonsregarde.js", "text/javascript; charset=utf-8");

    /// <summary>Serves the logo. Anonymous, like the script.</summary>
    /// <response code="200">The logo.</response>
    /// <returns>The logo.</returns>
    [HttpGet("web/logo.svg")]
    [AllowAnonymous]
    [Produces("image/svg+xml")]
    public ActionResult GetLogo() => Resource("logo.svg", "image/svg+xml");

    private static ActionResult<IReadOnlyList<SuggestedMovie>> ToResponse(IEnumerable<MovieCandidate> movies)
        => movies.Select(SuggestedMovie.From).ToArray();

    private BadRequestObjectResult InvalidRequest(IEnumerable<string> errors)
        => BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid request",
            Detail = string.Join(' ', errors)
        });

    /// <summary>
    /// Gets the user from the access token. The identifier sent by the client is never used to read data:
    /// it can only cause a refusal. Server API keys are refused because they are not linked to a user.
    /// </summary>
    private bool TryGetUser(Guid? requestedUserId, out Guid userId)
        => Guid.TryParse(User.FindFirstValue(UserIdClaim), out userId)
            && userId != Guid.Empty
            && (requestedUserId is null || requestedUserId == userId);

    private FileStreamResult Resource(string name, string contentType)
    {
        // Names are constants: no user input ever reaches this method.
        var stream = typeof(Plugin).Assembly.GetManifestResourceStream($"{typeof(Plugin).Namespace}.Web.{name}")
            ?? throw new InvalidOperationException($"Missing embedded resource {name}.");

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "public, max-age=86400";
        return File(stream, contentType);
    }
}
