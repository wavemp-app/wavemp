using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Caching.Stores;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Usages;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Library.Options;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Cleanup.Tests.Fakes;

/// <summary>
/// A media folder, a data folder and an import folder of a test with the library around them: the pictures that
/// count, the lyrics files without a song, the copies of replaced files, the online covers and the cache, all set by
/// the test.
/// </summary>
internal sealed class CleanupWorld : IDisposable
{
    public CleanupWorld()
    {
        Media = new TemporaryDirectory();
        Data = new TemporaryDirectory();
        Import = new TemporaryDirectory();
        Source = Sources.Add(Media.Path);
        Pictures.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => new PictureFileUsage([], UnusedPictures));
        Repository.ListLyricsFilesWithoutTrackAsync(Arg.Any<CancellationToken>()).Returns(_ => LyricsWithoutTrack);
        Repository.ListReplacedPictureCopiesAsync(Arg.Any<CancellationToken>()).Returns(_ => PictureCopies);
        Repository.ListReplacedLyricsCopiesAsync(Arg.Any<CancellationToken>()).Returns(_ => LyricsCopies);
        OnlineMetadata.ListOnlineCoverFileNamesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlySet<string>)KnownOnlineCovers);
        OnlineCovers.ListFileNames().Returns(_ => Directory.Exists(Data.Combine("online-covers"))
            ? [.. Directory.EnumerateFiles(Data.Combine("online-covers")).Select(Path.GetFileName).OfType<string>()]
            : []);
        Organize.ListRunningItemsAsync(Arg.Any<CancellationToken>()).Returns(_ => RunningItems);
        Cache.RootPath.Returns(Data.Combine("cache"));
        Cache.GetAreaPath(CacheArea.Covers).Returns(Data.Combine("cache/covers"));
        Cache.GetAreaPath(CacheArea.Transcodes).Returns(Data.Combine("cache/transcodes"));
        Cache.ListFiles().Returns(_ => CacheFiles);
    }

    public TemporaryDirectory Media { get; }

    public TemporaryDirectory Data { get; }

    public TemporaryDirectory Import { get; }

    public FakeSourceCatalog Sources { get; } = new();

    public MediaSourceInfo Source { get; }

    public IPictureUsageService Pictures { get; } = Substitute.For<IPictureUsageService>();

    public List<UnusedPictureFile> UnusedPictures { get; } = [];

    public ILibraryCleanupRepository Repository { get; } = Substitute.For<ILibraryCleanupRepository>();

    public List<CleanupFileRow> LyricsWithoutTrack { get; } = [];

    public List<ReplacedCopyRow> PictureCopies { get; } = [];

    public List<ReplacedCopyRow> LyricsCopies { get; } = [];

    public IOnlineMetadataRepository OnlineMetadata { get; } = Substitute.For<IOnlineMetadataRepository>();

    public IOnlineCoverFiles OnlineCovers { get; } = Substitute.For<IOnlineCoverFiles>();

    public HashSet<string> KnownOnlineCovers { get; } = [];

    public IOrganizeRepository Organize { get; } = Substitute.For<IOrganizeRepository>();

    public List<OrganizeItem> RunningItems { get; } = [];

    public ICacheStore Cache { get; } = Substitute.For<ICacheStore>();

    public List<CachedFile> CacheFiles { get; } = [];

    public FakeSnapshot<LibrarySettings> LibrarySettings { get; } = new(new LibrarySettings());

    public CleanupPlanner CreatePlanner(string? importPath = null)
    {
        return new CleanupPlanner(
            Sources,
            Pictures,
            Repository,
            OnlineMetadata,
            OnlineCovers,
            Organize,
            Cache,
            LibrarySettings,
            Microsoft.Extensions.Options.Options.Create(
                new LibraryImageOptions { RootPath = Data.Combine("library-images") }),
            Microsoft.Extensions.Options.Options.Create(new LyricsOptions { RootPath = Data.Combine("lyrics") }),
            Microsoft.Extensions.Options.Options.Create(
                new OnlineCoverOptions { RootPath = Data.Combine("online-covers") }),
            Microsoft.Extensions.Options.Options.Create(new ImportOptions { FolderPath = importPath ?? Import.Path }),
            TimeProvider.System,
            NullLogger<CleanupPlanner>.Instance);
    }

    /// <summary>
    /// Writes a picture of the media folder and lists it as unused.
    /// </summary>
    public void AddUnusedPicture(string relativePath, int size = 1, MediaSourceInfo? source = null)
    {
        source ??= Source;
        string path = Path.Combine(source.RootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[size]);
        UnusedPictures.Add(new UnusedPictureFile(Guid.NewGuid(), source.Id, relativePath, size, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Writes a lyrics file of the media folder and lists it as one without a song.
    /// </summary>
    public void AddLyricsWithoutTrack(string relativePath, int size = 1)
    {
        Media.Write(relativePath, size);
        LyricsWithoutTrack.Add(new CleanupFileRow(
            Guid.NewGuid(),
            Source.Id,
            relativePath,
            size,
            DateTimeOffset.UtcNow));
    }

    public void Dispose()
    {
        Media.Dispose();
        Data.Dispose();
        Import.Dispose();
    }
}
