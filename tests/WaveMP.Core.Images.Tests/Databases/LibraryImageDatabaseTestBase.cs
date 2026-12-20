using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Caching.Extensions;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Library.Extensions;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Scanning.Plans;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Core.Trash.Extensions;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Projections;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Images.Tests.Databases;

/// <summary>
/// A library of synthetic media created with ffmpeg in a temporary folder, scanned into a real PostgreSQL database,
/// with the services of the pictures of the library as the application registers them.
/// </summary>
[Category("Integration")]
public abstract class LibraryImageDatabaseTestBase
{
    private TestDatabase _database = null!;

    protected abstract string DatabaseName { get; }

    protected TemporaryDirectory Media { get; private set; } = null!;

    protected TemporaryDirectory Data { get; private set; } = null!;

    protected ServiceProvider Services { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUpDatabase()
    {
        _database = await TestDatabase.CreateMigratedAsync(DatabaseName);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDownDatabase()
    {
        await _database.DisposeAsync();
    }

    [SetUp]
    public async Task SetUpLibrary()
    {
        await using (WaveMpDbContext dbContext = _database.CreateDbContext())
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE replaced_pictures, online_covers, covers, media_files, tracks, albums, artists "
                + "RESTART IDENTITY CASCADE");
        }

        Media = new TemporaryDirectory();
        Data = new TemporaryDirectory();
        Services = CreateServices();
    }

    [TearDown]
    public async Task TearDownLibrary()
    {
        await Services.DisposeAsync();
        Media.Dispose();
        Data.Dispose();
    }

    protected WaveMpDbContext CreateDbContext()
    {
        return _database.CreateDbContext();
    }

    protected async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    protected Task AudioAsync(string relativePath, string title, string artist, string album)
    {
        return TestMediaGenerator.CreateAudioAsync(
            Media.Combine(relativePath),
            AudioFormat.Mp3,
            new TestTags { Title = title, Artist = artist, AlbumArtist = artist, Album = album });
    }

    protected async Task<byte[]> PictureAsync(string relativePath, int width = 120, int height = 120)
    {
        await TestMediaGenerator.CreateImageAsync(Media.Combine(relativePath), width, height);
        return await File.ReadAllBytesAsync(Media.Combine(relativePath));
    }

    /// <summary>
    /// A new picture outside the media folder, e.g. one an admin adds; the extension decides the format.
    /// </summary>
    protected async Task<byte[]> NewPictureAsync(string name, int width, int height)
    {
        string path = Data.Combine("new-pictures/" + name);
        await TestMediaGenerator.CreateImageAsync(path, width, height);
        return await File.ReadAllBytesAsync(path);
    }

    protected async Task ScanAsync()
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ILibraryScanner>().ScanAsync(ScanScope.Full, Guid.NewGuid());
    }

    protected async Task<Guid> AlbumIdAsync(string title)
    {
        await using WaveMpDbContext db = CreateDbContext();
        return await db.Albums.Where(album => album.Title == title).Select(album => album.Id).SingleAsync();
    }

    protected async Task<Guid> TrackIdAsync(string title)
    {
        await using WaveMpDbContext db = CreateDbContext();
        return await db.Tracks.Where(track => track.Title == title).Select(track => track.Id).SingleAsync();
    }

    /// <summary>
    /// A cover kept in the data folder as earlier versions and the online search stored them.
    /// </summary>
    protected async Task<OnlineCover> StoreCoverAsync(Guid? albumId, Guid? trackId, byte[] picture)
    {
        var id = Guid.CreateVersion7();
        string extension = ImageFormats.Detect(picture) == ImageFormats.Png ? "png" : "jpg";
        OnlineCover cover = new()
        {
            Id = id,
            AlbumId = albumId,
            TrackId = trackId,
            FileName = $"{id:N}.{extension}",
            MimeType = ImageFormats.Detect(picture)!,
            Size = picture.LongLength,
            ReleaseId = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        Directory.CreateDirectory(Data.Combine("online-covers"));
        await File.WriteAllBytesAsync(Data.Combine("online-covers/" + cover.FileName), picture);
        await using WaveMpDbContext db = CreateDbContext();
        db.OnlineCovers.Add(cover);
        await db.SaveChangesAsync();
        return cover;
    }

    protected async Task<int> StoredCoverCountAsync()
    {
        await using WaveMpDbContext db = CreateDbContext();
        return await db.OnlineCovers.CountAsync();
    }

    protected string[] DataCoverFiles()
    {
        string folder = Data.Combine("online-covers");
        return Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder).Select(Path.GetFileName)!] : [];
    }

    /// <summary>
    /// The picture an album shows: the bytes of its first cover.
    /// </summary>
    protected async Task<byte[]?> ShownAlbumCoverAsync(Guid albumId)
    {
        CoverCandidates candidates = await InScopeAsync(services =>
            services.GetRequiredService<ICoverService>().GetAlbumCandidatesAsync(albumId));
        return candidates.Ordered.Count == 0 ? null : await BytesOfAsync(candidates.Ordered[0]);
    }

    /// <summary>
    /// The picture a song shows: the bytes of its first cover.
    /// </summary>
    protected async Task<byte[]?> ShownTrackCoverAsync(Guid trackId)
    {
        CoverCandidates candidates = await InScopeAsync(services =>
            services.GetRequiredService<ICoverService>().GetTrackCandidatesAsync(trackId));
        return candidates.Ordered.Count == 0 ? null : await BytesOfAsync(candidates.Ordered[0]);
    }

    /// <summary>
    /// The own cover of a song, whether or not its album has a picture: the bytes of its first own cover.
    /// </summary>
    protected async Task<byte[]?> OwnTrackCoverAsync(Guid trackId)
    {
        CoverCandidates candidates = await InScopeAsync(services =>
            services.GetRequiredService<ICoverService>().GetTrackOwnCandidatesAsync(trackId));
        return candidates.Ordered.Count == 0 ? null : await BytesOfAsync(candidates.Ordered[0]);
    }

    /// <summary>
    /// The path and a hash of the content of every file below the media folder, to prove what changed.
    /// </summary>
    protected IReadOnlyDictionary<string, string> MediaSnapshot()
    {
        return Directory.EnumerateFiles(Media.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(Media.Path, path).Replace('\\', '/'),
                path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
                StringComparer.Ordinal);
    }

    private async Task<byte[]?> BytesOfAsync(CoverCandidateRow candidate)
    {
        if (candidate.Source == CoverSource.Online)
        {
            await using WaveMpDbContext db = CreateDbContext();
            string fileName = await db.OnlineCovers.Where(cover => cover.Id == candidate.CoverId)
                .Select(cover => cover.FileName)
                .SingleAsync();
            return await File.ReadAllBytesAsync(Data.Combine("online-covers/" + fileName));
        }

        return candidate.Source == CoverSource.File
            ? await File.ReadAllBytesAsync(Media.Combine(candidate.RelativePath))
            : null;
    }

    private ServiceProvider CreateServices()
    {
        Dictionary<string, string?> settings = TestDatabaseSettings.ToConfiguration(DatabaseName);
        settings["MEDIA_PATH"] = Media.Path;
        settings["DATA_PATH"] = Data.Path;
        settings["Metadata:FfprobePath"] = FfmpegTool.FfprobePath;
        settings["Caching:FfmpegPath"] = FfmpegTool.FfmpegPath;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddWaveMpData();
        services.AddWaveMpSettings();
        services.AddWaveMpMetadata();
        services.AddWaveMpJobs();
        services.AddWaveMpScanning();
        services.AddWaveMpLibrary();
        services.AddWaveMpCaching();
        services.AddWaveMpTrash();
        services.AddWaveMpLibraryImages();
        return services.BuildServiceProvider();
    }
}
