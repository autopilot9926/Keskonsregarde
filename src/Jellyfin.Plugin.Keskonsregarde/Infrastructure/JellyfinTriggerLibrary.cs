using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;

namespace Jellyfin.Plugin.Keskonsregarde.Infrastructure;

/// <summary>Creates, scans and removes the library of the trigger videos.</summary>
public sealed class JellyfinTriggerLibrary : ITriggerLibrary
{
    private readonly ILibraryManager _libraryManager;
    private readonly IProviderManager _providerManager;
    private readonly IFileSystem _fileSystem;

    /// <summary>Initializes a new instance of the <see cref="JellyfinTriggerLibrary"/> class.</summary>
    /// <param name="libraryManager">The Jellyfin library manager.</param>
    /// <param name="providerManager">The Jellyfin provider manager.</param>
    /// <param name="fileSystem">The Jellyfin file system.</param>
    public JellyfinTriggerLibrary(ILibraryManager libraryManager, IProviderManager providerManager, IFileSystem fileSystem)
    {
        _libraryManager = libraryManager;
        _providerManager = providerManager;
        _fileSystem = fileSystem;
    }

    /// <inheritdoc />
    public string? FindName(string folder) => Find(folder)?.Name;

    /// <inheritdoc />
    public Guid? FindId(string folder) => Guid.TryParse(Find(folder)?.ItemId, out var id) ? id : null;

    /// <inheritdoc />
    public async Task CreateAsync(string name, string folder, byte[] picture)
    {
        await _libraryManager.AddVirtualFolder(
            name,
            CollectionTypeOptions.homevideos,
            new LibraryOptions
            {
                PathInfos = [new MediaPathInfo(folder)],
                EnableRealtimeMonitor = false,

                // Otherwise the pictures of the videos would be listed as photos.
                EnablePhotos = false,

                // The plugin writes the titles: with savers, Jellyfin would not read them again after a change.
                MetadataSavers = [],
                TypeOptions = [new TypeOptions { Type = "Video", MetadataFetchers = [], ImageFetchers = [] }]
            },
            refreshLibrary: false).ConfigureAwait(false);

        await EnsureFolderAsync(folder).ConfigureAwait(false);

        if (FindId(folder) is { } id && _libraryManager.GetItemById(id) is { } library)
        {
            using var stream = new MemoryStream(picture);
            await _providerManager.SaveImage(library, stream, "image/jpeg", ImageType.Primary, null, CancellationToken.None).ConfigureAwait(false);
            await library.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task RefreshAsync(string folder)
    {
        await EnsureFolderAsync(folder).ConfigureAwait(false);
        if (FindId(folder) is { } id && _libraryManager.GetItemById(id) is { } library)
        {
            // Awaited rather than queued, so that the library is never removed in the middle of its scan. A lighter refresh would miss a change made less than a minute after the last one.
            var options = new MetadataRefreshOptions(new DirectoryService(_fileSystem))
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.FullRefresh,
                ReplaceAllMetadata = true
            };
            await _providerManager.RefreshFullItem(library, options, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string name)
    {
        // Asking Jellyfin to refresh would scan every library of the server; updating the list of libraries is enough.
        await _libraryManager.RemoveVirtualFolder(name, refreshLibrary: false).ConfigureAwait(false);
        await _libraryManager.ValidateTopLibraryFolders(CancellationToken.None, removeRoot: true).ConfigureAwait(false);
    }

    /// <summary>
    /// Up to 10.11.0, a library added without a scan is listed, but its folder only exists once Jellyfin has checked
    /// its libraries again: until then it has no identifier and nothing can be scanned or shown.
    /// </summary>
    private async Task EnsureFolderAsync(string folder)
    {
        if (Find(folder) is not null && FindId(folder) is null)
        {
            await _libraryManager.ValidateTopLibraryFolders(CancellationToken.None).ConfigureAwait(false);
        }
    }

    // Found by its folder, so that renaming the library in the dashboard is fine.
    private VirtualFolderInfo? Find(string folder)
        => _libraryManager.GetVirtualFolders()
            .FirstOrDefault(library => library.Locations?.Contains(folder, StringComparer.OrdinalIgnoreCase) == true);
}
