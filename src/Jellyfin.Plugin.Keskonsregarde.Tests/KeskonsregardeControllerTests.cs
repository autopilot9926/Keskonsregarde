using System;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Jellyfin.Plugin.Keskonsregarde.Api;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;
using static Jellyfin.Plugin.Keskonsregarde.Tests.TestData;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

public class KeskonsregardeControllerTests
{
    private static readonly Guid _user = Guid.NewGuid();

    private readonly IMovieSelector _selector = Substitute.For<IMovieSelector>();
    private readonly IMediaRepository _repository = Repository();
    private readonly IRequestThrottle _throttle = Substitute.For<IRequestThrottle>();
    private readonly ITriggerLibrary _library = Substitute.For<ITriggerLibrary>();

    public KeskonsregardeControllerTests()
    {
        _throttle.TryAcquire(default).ReturnsForAnyArgs(true);
        _repository.GetGenres(_user).Returns(["Horreur", "Western"]);
        _selector.Draw(default, default!, default).ReturnsForAnyArgs([Movie("Alien", path: "/secret/alien.mkv")]);
    }

    [Fact]
    public void Suggests_movies_to_the_user_of_the_token()
    {
        var movies = Controller(_user).Suggest(new() { UserId = _user, Count = 2 }).Value;

        Assert.Equal("Alien", Assert.Single(movies!).Name);
        _selector.Received(1).Draw(_user, Arg.Any<SelectionCriteria>(), 2);
    }

    [Fact]
    public void Refuses_to_act_for_another_user()
    {
        var controller = Controller(_user);
        var other = Guid.NewGuid();

        Assert.IsType<ForbidResult>(controller.Suggest(new() { UserId = other }).Result);
        Assert.IsType<ForbidResult>(controller.GetGenres(other).Result);
        Assert.Empty(_selector.ReceivedCalls());
        _repository.DidNotReceiveWithAnyArgs().GetGenres(default);
    }

    [Fact]
    public void Refuses_tokens_without_user()
    {
        // Jellyfin gives API keys an empty user identifier.
        foreach (var controller in new[] { Controller(Guid.Empty), Controller(null) })
        {
            Assert.IsType<ForbidResult>(controller.Suggest(new()).Result);
            Assert.IsType<ForbidResult>(controller.GetGenres().Result);
            Assert.IsType<ForbidResult>(controller.TestTrigger(new()).Result);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public void Refuses_an_out_of_range_count(int count)
        => AssertBadRequest(Controller(_user).Suggest(new() { Count = count }).Result);

    [Fact]
    public void Refuses_invalid_criteria()
    {
        AssertBadRequest(Controller(_user).Suggest(new() { Mood = (Mood)99 }).Result);
        AssertBadRequest(Controller(_user).TestTrigger(new() { Duration = (DurationFilter)99 }).Result);
    }

    [Fact]
    public void Refuses_too_many_requests()
    {
        _throttle.TryAcquire(_user).Returns(false);

        var result = Assert.IsType<StatusCodeResult>(Controller(_user).Suggest(new()).Result);

        Assert.Equal(StatusCodes.Status429TooManyRequests, result.StatusCode);
        Assert.Empty(_selector.ReceivedCalls());
    }

    [Fact]
    public void Never_discloses_file_paths()
        => Assert.DoesNotContain("secret", JsonSerializer.Serialize(Controller(_user).Suggest(new()).Value), StringComparison.Ordinal);

    [Fact]
    public void Gives_the_library_only_while_the_tv_mode_is_on()
    {
        var id = Guid.NewGuid();
        _library.FindId("/data").Returns(id);

        Assert.Null(Controller(_user).GetSettings().Value!.LibraryId);
        Assert.Equal(id, Controller(_user, new PluginSettings { TriggersEnabled = true, VideoFolder = "/data" }).GetSettings().Value!.LibraryId);
    }

    [Fact]
    public void Testing_a_profile_does_not_touch_the_history()
    {
        Controller(_user).TestTrigger(new TriggerProfileConfiguration { Mood = Mood.Think });

        _selector.Received(1).Draw(_user, Arg.Is<SelectionCriteria>(c => c.Mood == Mood.Think), 1, false);
    }

    [Fact]
    public void Every_endpoint_has_the_expected_protection()
    {
        Assert.NotNull(typeof(KeskonsregardeController).GetCustomAttribute<AuthorizeAttribute>());

        var actions = typeof(KeskonsregardeController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .ToArray();

        Assert.Equal(
            [nameof(KeskonsregardeController.GetLogo), nameof(KeskonsregardeController.GetQuizScript)],
            actions.Where(a => a.GetCustomAttribute<AllowAnonymousAttribute>() is not null).Select(a => a.Name).Order());
        Assert.Equal(
            [nameof(KeskonsregardeController.GetTriggers), nameof(KeskonsregardeController.TestTrigger)],
            actions.Where(a => a.GetCustomAttribute<AuthorizeAttribute>()?.Policy == Policies.RequiresElevation).Select(a => a.Name).Order());
    }

    private static void AssertBadRequest(ActionResult? result) => Assert.IsType<BadRequestObjectResult>(result);

    private KeskonsregardeController Controller(Guid? userId, PluginSettings? settings = null)
    {
        var identity = new ClaimsIdentity("test");
        if (userId is { } id)
        {
            identity.AddClaim(new Claim(KeskonsregardeController.UserIdClaim, id.ToString("N")));
        }

        return new KeskonsregardeController(_selector, _repository, Settings(settings ?? new PluginSettings()), _throttle, _library)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }
}
