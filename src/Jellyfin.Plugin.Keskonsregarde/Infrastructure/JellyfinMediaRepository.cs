using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Keskonsregarde.Compat;
using Jellyfin.Plugin.Keskonsregarde.Core;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Library;

namespace Jellyfin.Plugin.Keskonsregarde.Infrastructure;

/// <summary>The only class that talks to ILibraryManager.</summary>
public sealed class JellyfinMediaRepository : IMediaRepository
{
    private const int MaxShortVideos = 500;

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;

    /// <summary>Initializes a new instance of the <see cref="JellyfinMediaRepository"/> class.</summary>
    /// <param name="libraryManager">The Jellyfin library manager.</param>
    /// <param name="userManager">The Jellyfin user manager.</param>
    public JellyfinMediaRepository(ILibraryManager libraryManager, IUserManager userManager)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
    }

    /// <inheritdoc />
    public IReadOnlyList<MovieCandidate> GetMovies(Guid userId, WatchStatus status, double? minRating)
    {
        var user = _userManager.GetUserById(userId);
        if (user is null)
        {
            return [];
        }

        bool? isPlayed = status switch
        {
            WatchStatus.Unwatched => false,
            WatchStatus.Watched => true,
            _ => null
        };

        // Setting the user applies library access, parental control and blocked tags.
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie],
            Recursive = true,
            IsVirtualItem = false,
            IsPlayed = isPlayed,
            MinCommunityRating = minRating,
            DtoOptions = JellyfinCompat.MovieFields(withImages: true)
        };

        return [.. _libraryManager.GetItemList(query).Select(item => ToCandidate(item, isPlayed))];
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetGenres(Guid userId)
    {
        var user = _userManager.GetUserById(userId);
        if (user is null)
        {
            return [];
        }

        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie],
            Recursive = true,
            DtoOptions = new DtoOptions(false)
        };

        return [.. _libraryManager.GetGenres(query).Items
            .Select(result => result.Item.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <inheritdoc />
    public bool CanUserPlay(Guid userId, Guid itemId)
    {
        var user = _userManager.GetUserById(userId);
        return user is not null
            && _libraryManager.GetItemById<BaseItem>(itemId, user) is { } item
            && item.GetPlayAccess(user) == PlayAccess.Full;
    }

    /// <inheritdoc />
    public IReadOnlyList<MovieCandidate> GetShortVideos(TimeSpan maxRuntime)
    {
        var query = new InternalItemsQuery
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Video],
            Recursive = true,
            IsVirtualItem = false,
            DtoOptions = JellyfinCompat.MovieFields(withImages: false)
        };

        return [.. _libraryManager.GetItemList(query)
            .Where(item => item.RunTimeTicks > 0 && item.RunTimeTicks <= maxRuntime.Ticks)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxShortVideos)
            .Select(item => ToCandidate(item, null))];
    }

    private static MovieCandidate ToCandidate(BaseItem item, bool? isPlayed) => new()
    {
        Id = item.Id,
        Name = item.Name ?? string.Empty,
        Path = item.Path,
        Year = item.ProductionYear,
        Runtime = item.RunTimeTicks is { } ticks ? TimeSpan.FromTicks(ticks) : null,
        Genres = item.Genres ?? [],
        Is4K = item.Width >= 3800,
        Saga = (item as Movie)?.CollectionName,
        CommunityRating = item.CommunityRating is { } rating ? Math.Round(rating, 1) : null,
        Overview = item.Overview,
        HasPoster = item.HasImage(ImageType.Primary, 0),
        IsPlayed = isPlayed
    };
}
