using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Services;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

/// <summary>The videos and the library follow the settings, and leave nothing behind.</summary>
public sealed class TriggerVideoServiceTests : IDisposable
{
    private readonly string _parent = Directory.CreateTempSubdirectory("keskonsregarde-").FullName;
    private readonly ITriggerLibrary _library = Substitute.For<ITriggerLibrary>();
    private readonly TriggerVideoService _service;
    private readonly PluginConfiguration _configuration = new() { EnableTriggers = true };

    public TriggerVideoServiceTests()
    {
        _service = new TriggerVideoService(_library);
        _library.FindName(Folder).Returns((string?)null);
        DefaultConfiguration.Apply(_configuration, "fr-FR");
    }

    private string Folder => Path.Combine(_parent, "videos");

    private PluginSettings Settings => ConfigurationMapper.ToSettings(_configuration, Folder);

    public void Dispose()
    {
        _service.Dispose();
        Directory.Delete(_parent, recursive: true);
    }

    [Fact]
    public async Task EnablingCreatesTheLibraryWithOneCompleteVideoPerDraw()
    {
        await _service.SyncAsync(Settings, manageLibrary: true);

        Assert.Equal(_configuration.Profiles.Length * 3, Directory.GetFiles(Folder).Length);
        foreach (var profile in Settings.Profiles)
        {
            Assert.True(File.Exists(profile.VideoPath));
            Assert.True(File.Exists(Path.ChangeExtension(profile.VideoPath, ".jpg")));
            Assert.Equal(profile.Name, XDocument.Load(Path.ChangeExtension(profile.VideoPath, ".nfo")!).Root!.Element("title")!.Value);
        }

        await _library.Received(1).CreateAsync(TriggerVideoService.LibraryName, Folder, Arg.Any<byte[]>());
        await _library.Received(1).RefreshAsync(Folder);
    }

    [Fact]
    public async Task NothingIsDoneAgainWhenNothingChanged()
    {
        await _service.SyncAsync(Settings, manageLibrary: true);
        _library.FindName(Folder).Returns("Keskonsregarde");
        _library.ClearReceivedCalls();

        await _service.SyncAsync(Settings, manageLibrary: true);

        await _library.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default!);
        await _library.DidNotReceiveWithAnyArgs().RefreshAsync(default!);
    }

    [Fact]
    public async Task StartupNeverBringsBackALibraryThatWasDeleted()
    {
        await _service.SyncAsync(Settings, manageLibrary: false);

        await _library.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default!);
    }

    [Fact]
    public async Task RemovedDisabledAndCustomDrawsHaveNoVideo()
    {
        await _service.SyncAsync(Settings, manageLibrary: true);
        _configuration.Profiles = _configuration.Profiles[..3];
        _configuration.Profiles[1].Enabled = false;
        _configuration.Profiles[2].VideoPath = "/media/mine.mp4";

        await _service.SyncAsync(Settings, manageLibrary: true);

        Assert.Equal(3, Directory.GetFiles(Folder).Length);
        Assert.All(Directory.GetFiles(Folder), file => Assert.Contains(_configuration.Profiles[0].Id.ToString("N"), file, StringComparison.Ordinal));
    }

    [Fact]
    public async Task DisablingAndUninstallingRemoveEverything()
    {
        await _service.SyncAsync(Settings, manageLibrary: true);
        _library.FindName(Folder).Returns("Renamed by the admin");
        _configuration.EnableTriggers = false;

        await _service.SyncAsync(Settings, manageLibrary: true);

        Assert.False(Directory.Exists(Folder));
        await _library.Received(1).RemoveAsync("Renamed by the admin");

        Directory.CreateDirectory(Folder);
        await _service.UninstallAsync(Folder);
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public async Task ANameNeverReachesAPathNorBreaksTheMetadata()
    {
        const string Name = "../../<b>&evil</b>";
        _configuration.Profiles = [new TriggerProfileConfiguration { Id = Guid.NewGuid(), Name = Name }];

        await _service.SyncAsync(Settings, manageLibrary: true);

        Assert.Equal([Folder], Directory.GetFileSystemEntries(_parent));
        var nfo = Directory.GetFiles(Folder, "*.nfo").Single();
        Assert.Equal(Name, XDocument.Load(nfo).Root!.Element("title")!.Value);
    }

    [Fact]
    public void DefaultsAreValidFollowTheLanguageAndAreCreatedOnce()
    {
        var english = new PluginConfiguration();

        Assert.True(DefaultConfiguration.Apply(english, "en-US"));
        Assert.Equal("Surprise me", english.Profiles[0].Name);
        Assert.Equal("Surprise", _configuration.Profiles[0].Name);
        Assert.Empty(ConfigurationMapper.Validate(english));
        Assert.Empty(ConfigurationMapper.Validate(_configuration));

        english.Profiles = [];
        Assert.False(DefaultConfiguration.Apply(english, "en-US"));
        Assert.Empty(english.Profiles);
    }
}
