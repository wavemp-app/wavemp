using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WaveMP.Data.Interceptors;
using WaveMP.Data.Migrators;
using WaveMP.Data.Options;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="WaveMpDbContext"/> with PostgreSQL and the repositories. The connection settings are read
    /// from <c>DB_HOST</c>, <c>DB_PORT</c>, <c>DB_NAME</c>, <c>DB_USER</c> and <c>DB_PASSWORD</c> and validated when
    /// the options are first resolved. A transaction operation that the caller canceled is not logged as an error
    /// (see <see cref="TransactionErrorLogInterceptor"/>).
    /// </summary>
    public static IServiceCollection AddWaveMpData(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>(BindDatabaseOptions)
            .ValidateDataAnnotations();

        // One instance for every context, so EF Core keeps one internal service provider.
        services.AddSingleton<TransactionErrorLogInterceptor>();
        services.AddDbContext<WaveMpDbContext>((serviceProvider, options) =>
        {
            DatabaseOptions databaseOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            options
                .UseWaveMpNpgsql(
                    databaseOptions.BuildConnectionString(),
                    npgsql => npgsql.EnableRetryOnFailure())
                .UseTransactionErrorLog(serviceProvider.GetRequiredService<TransactionErrorLogInterceptor>());
        });

        services.AddScoped<IDatabaseMigrator, DatabaseMigrator>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IPlaylistImportPresetRepository, PlaylistImportPresetRepository>();
        services.AddScoped<IServerSecretRepository, ServerSecretRepository>();
        services.AddScoped<IServerSettingRepository, ServerSettingRepository>();
        services.AddScoped<IJobRunRepository, JobRunRepository>();
        services.AddScoped<ISongAnalysisRepository, SongAnalysisRepository>();
        services.AddScoped<IMediaSourceRepository, MediaSourceRepository>();
        services.AddScoped<ILibraryScanRepository, LibraryScanRepository>();
        services.AddScoped<IArtistRepository, ArtistRepository>();
        services.AddScoped<IArtistPictureRepository, ArtistPictureRepository>();
        services.AddScoped<IAlbumRepository, AlbumRepository>();
        services.AddScoped<IOnlineMetadataRepository, OnlineMetadataRepository>();
        services.AddScoped<ILibraryImageRepository, LibraryImageRepository>();
        services.AddScoped<IReplacedPictureRepository, ReplacedPictureRepository>();
        services.AddScoped<IReplacedLyricsFileRepository, ReplacedLyricsFileRepository>();
        services.AddScoped<ILibraryCleanupRepository, LibraryCleanupRepository>();
        services.AddScoped<ITrashedFileRepository, TrashedFileRepository>();
        services.AddScoped<IImportItemRepository, ImportItemRepository>();
        services.AddScoped<ICdRipRepository, CdRipRepository>();
        services.AddSingleton(RandomSeeds.Shared);
        services.AddScoped<ITrackRepository, TrackRepository>();
        services.AddScoped<ITrackDeletionRepository, TrackDeletionRepository>();
        services.AddScoped<ITrackDuplicateRepository, TrackDuplicateRepository>();
        services.AddScoped<ITrackMergeRepository, TrackMergeRepository>();
        services.AddScoped<ICoverRepository, CoverRepository>();
        services.AddScoped<IFileSelectionRepository, FileSelectionRepository>();
        services.AddScoped<ITrackMetadataRepository, TrackMetadataRepository>();
        services.AddScoped<IPlayHistoryRepository, PlayHistoryRepository>();
        services.AddScoped<IRecapShareRepository, RecapShareRepository>();
        services.AddScoped<IPlaybackStateRepository, PlaybackStateRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<IPlaylistRepository, PlaylistRepository>();
        services.AddScoped<IWantedTrackRepository, WantedTrackRepository>();
        services.AddScoped<ISearchSubjectRepository, SearchSubjectRepository>();
        services.AddScoped<ISmartPlaylistRepository, SmartPlaylistRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<ITrackRatingRepository, TrackRatingRepository>();
        services.AddScoped<ILibraryImportRepository, LibraryImportRepository>();
        services.AddScoped<ITrackDislikeRepository, TrackDislikeRepository>();
        services.AddScoped<IAutoplayRepository, AutoplayRepository>();
        services.AddScoped<ITrackSkipRepository, TrackSkipRepository>();
        services.AddScoped<IRadioRepository, RadioRepository>();
        services.AddScoped<IGenrePlaceholderRepository, GenrePlaceholderRepository>();
        services.AddScoped<ILyricsRepository, LyricsRepository>();
        services.AddScoped<IGenreLookupRepository, GenreLookupRepository>();
        services.AddScoped<ITrackReviewRepository, TrackReviewRepository>();
        services.AddScoped<IProtectedFileRepository, ProtectedFileRepository>();
        services.AddScoped<ILibraryIssueRepository, LibraryIssueRepository>();
        services.AddScoped<IScrobbleRepository, ScrobbleRepository>();
        services.AddScoped<ISubsonicRepository, SubsonicRepository>();
        services.AddScoped<IOrganizeRepository, OrganizeRepository>();
        services.AddScoped<IAutoOrganizeRepository, AutoOrganizeRepository>();
        services.AddScoped<IOwnAlbumRepository, OwnAlbumRepository>();
        services.AddScoped<INameKeyUpgradeRepository, NameKeyUpgradeRepository>();
        services.AddScoped<ISearchKeyUpgradeRepository, SearchKeyUpgradeRepository>();
        services.AddScoped<ISortKeyUpgradeRepository, SortKeyUpgradeRepository>();
        services.AddScoped<IArtistAliasRepository, ArtistAliasRepository>();
        services.AddScoped<IServiceKeyRepository, ServiceKeyRepository>();
        services.AddScoped<IServiceKeyImportRepository, ServiceKeyImportRepository>();
        services.AddScoped<IStreamingConnectionRepository, StreamingConnectionRepository>();

        return services;
    }

    /// <summary>
    /// Maps the flat environment variables onto <see cref="DatabaseOptions"/>. Missing values keep their defaults.
    /// </summary>
    public static void BindDatabaseOptions(DatabaseOptions options, IConfiguration configuration)
    {
        BindDatabaseOptions(options, key => configuration[key]);
    }

    /// <summary>
    /// Maps the flat variables returned by <paramref name="getValue"/> onto <see cref="DatabaseOptions"/>.
    /// </summary>
    internal static void BindDatabaseOptions(DatabaseOptions options, Func<string, string?> getValue)
    {
        options.Host = getValue("DB_HOST") ?? options.Host;
        options.Name = getValue("DB_NAME") ?? options.Name;
        options.User = getValue("DB_USER") ?? options.User;
        options.Password = getValue("DB_PASSWORD") ?? options.Password;

        string? port = getValue("DB_PORT");
        if (port is not null)
        {
            options.Port = int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                ? value
                : 0;
        }
    }
}
