using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WaveMP.Data.Configurations;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Texts;

namespace WaveMP.Data;

/// <summary>
/// Database context of WaveMP. The mapping of each entity lives in its own configuration in <c>Configurations</c>.
/// </summary>
public class WaveMpDbContext(DbContextOptions<WaveMpDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserSettings> UserSettings => Set<UserSettings>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    public DbSet<PlaylistImportPreset> PlaylistImportPresets => Set<PlaylistImportPreset>();

    public DbSet<ServerSecret> ServerSecrets => Set<ServerSecret>();

    public DbSet<ServerSetting> ServerSettings => Set<ServerSetting>();

    public DbSet<JobRun> JobRuns => Set<JobRun>();

    public DbSet<MediaSource> MediaSources => Set<MediaSource>();

    public DbSet<Artist> Artists => Set<Artist>();

    public DbSet<ArtistMove> ArtistMoves => Set<ArtistMove>();

    public DbSet<ArtistPicture> ArtistPictures => Set<ArtistPicture>();

    public DbSet<ArtistAlias> ArtistAliases => Set<ArtistAlias>();

    public DbSet<Album> Albums => Set<Album>();

    public DbSet<Genre> Genres => Set<Genre>();

    public DbSet<Mood> Moods => Set<Mood>();

    public DbSet<AlbumMove> AlbumMoves => Set<AlbumMove>();

    public DbSet<Track> Tracks => Set<Track>();

    public DbSet<TrackArtistCredit> TrackArtistCredits => Set<TrackArtistCredit>();

    public DbSet<AlbumArtistCredit> AlbumArtistCredits => Set<AlbumArtistCredit>();

    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    public DbSet<MediaFileAnalysis> MediaFileAnalyses => Set<MediaFileAnalysis>();

    public DbSet<Cover> Covers => Set<Cover>();

    public DbSet<OnlineCover> OnlineCovers => Set<OnlineCover>();

    public DbSet<TrackFileSelection> TrackFileSelections => Set<TrackFileSelection>();

    public DbSet<TagBackup> TagBackups => Set<TagBackup>();

    public DbSet<PlayHistoryEntry> PlayHistory => Set<PlayHistoryEntry>();

    public DbSet<PlaybackState> PlaybackStates => Set<PlaybackState>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<Playlist> Playlists => Set<Playlist>();

    public DbSet<PlaylistEntry> PlaylistEntries => Set<PlaylistEntry>();

    public DbSet<SmartPlaylist> SmartPlaylists => Set<SmartPlaylist>();

    public DbSet<Favorite> Favorites => Set<Favorite>();

    public DbSet<TrackRating> TrackRatings => Set<TrackRating>();

    public DbSet<TrackDislike> TrackDislikes => Set<TrackDislike>();

    public DbSet<TrackSkip> TrackSkips => Set<TrackSkip>();

    public DbSet<ReplacedPicture> ReplacedPictures => Set<ReplacedPicture>();

    public DbSet<ReplacedLyricsFile> ReplacedLyricsFiles => Set<ReplacedLyricsFile>();

    public DbSet<TrashedFile> TrashedFiles => Set<TrashedFile>();

    public DbSet<ImportItem> ImportItems => Set<ImportItem>();

    public DbSet<CdRip> CdRips => Set<CdRip>();

    public DbSet<CdRipTrack> CdRipTracks => Set<CdRipTrack>();

    public DbSet<LyricsDownload> LyricsDownloads => Set<LyricsDownload>();

    public DbSet<GenreLookup> GenreLookups => Set<GenreLookup>();

    public DbSet<OnlineGenreCacheEntry> OnlineGenreCache => Set<OnlineGenreCacheEntry>();

    public DbSet<ScrobbleConnection> ScrobbleConnections => Set<ScrobbleConnection>();

    public DbSet<ScrobbleQueueEntry> ScrobbleQueue => Set<ScrobbleQueueEntry>();

    public DbSet<SubsonicAccount> SubsonicAccounts => Set<SubsonicAccount>();

    public DbSet<LibraryIssue> LibraryIssues => Set<LibraryIssue>();

    public DbSet<LibraryCheck> LibraryChecks => Set<LibraryCheck>();

    public DbSet<RecapShare> RecapShares => Set<RecapShare>();

    public DbSet<OwnAlbum> OwnAlbums => Set<OwnAlbum>();

    public DbSet<OwnAlbumTrack> OwnAlbumTracks => Set<OwnAlbumTrack>();

    public DbSet<OrganizeOperation> OrganizeOperations => Set<OrganizeOperation>();

    public DbSet<OrganizeItem> OrganizeItems => Set<OrganizeItem>();

    public DbSet<OrganizeFileMove> OrganizeFileMoves => Set<OrganizeFileMove>();

    public DbSet<DataUpgrade> DataUpgrades => Set<DataUpgrade>();

    public DbSet<ServiceKey> ServiceKeys => Set<ServiceKey>();

    public DbSet<StreamingConnection> StreamingConnections => Set<StreamingConnection>();

    public DbSet<WantedTrack> WantedTracks => Set<WantedTrack>();

    public DbSet<WantedTrackMatch> WantedTrackMatches => Set<WantedTrackMatch>();

    public DbSet<TrackDistinction> TrackDistinctions => Set<TrackDistinction>();

    public DbSet<AutoOrganizeEntry> AutoOrganizeQueue => Set<AutoOrganizeEntry>();

    /// <summary>
    /// PostgreSQL extension of the fault-tolerant library search (trigrams). It is part of the official image and
    /// trusted since PostgreSQL 13, so the owner of the database can create it.
    /// </summary>
    public const string TrigramExtension = "pg_trgm";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension(TrigramExtension);
        RandomSelection.Configure(modelBuilder);

        // Applied one by one instead of scanning the assembly: a scan also loads the design-time types, whose
        // dependency (Microsoft.EntityFrameworkCore.Design) is not part of the published service. A configuration
        // that is missing here shows up as a pending model change in the tests.
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new SessionConfiguration());
        modelBuilder.ApplyConfiguration(new ApiKeyConfiguration());
        modelBuilder.ApplyConfiguration(new PlaylistImportPresetConfiguration());
        modelBuilder.ApplyConfiguration(new ServerSecretConfiguration());
        modelBuilder.ApplyConfiguration(new ServerSettingConfiguration());
        modelBuilder.ApplyConfiguration(new JobRunConfiguration());
        modelBuilder.ApplyConfiguration(new MediaSourceConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistMoveConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistPictureConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistAliasConfiguration());
        modelBuilder.ApplyConfiguration(new AlbumConfiguration());
        modelBuilder.ApplyConfiguration(new AlbumMoveConfiguration());
        modelBuilder.ApplyConfiguration(new GenreConfiguration());
        modelBuilder.ApplyConfiguration(new MoodConfiguration());
        modelBuilder.ApplyConfiguration(new TrackConfiguration());
        modelBuilder.ApplyConfiguration(new TrackArtistCreditConfiguration());
        modelBuilder.ApplyConfiguration(new AlbumArtistCreditConfiguration());
        modelBuilder.ApplyConfiguration(new MediaFileConfiguration());
        modelBuilder.ApplyConfiguration(new MediaFileAnalysisConfiguration());
        modelBuilder.ApplyConfiguration(new CoverConfiguration());
        modelBuilder.ApplyConfiguration(new OnlineCoverConfiguration());
        modelBuilder.ApplyConfiguration(new TrackFileSelectionConfiguration());
        modelBuilder.ApplyConfiguration(new TagBackupConfiguration());
        modelBuilder.ApplyConfiguration(new PlayHistoryEntryConfiguration());
        modelBuilder.ApplyConfiguration(new PlaybackStateConfiguration());
        modelBuilder.ApplyConfiguration(new DeviceConfiguration());
        modelBuilder.ApplyConfiguration(new PlaylistConfiguration());
        modelBuilder.ApplyConfiguration(new PlaylistEntryConfiguration());
        modelBuilder.ApplyConfiguration(new SmartPlaylistConfiguration());
        modelBuilder.ApplyConfiguration(new FavoriteConfiguration());
        modelBuilder.ApplyConfiguration(new TrackRatingConfiguration());
        modelBuilder.ApplyConfiguration(new TrackDislikeConfiguration());
        modelBuilder.ApplyConfiguration(new TrackSkipConfiguration());
        modelBuilder.ApplyConfiguration(new LyricsDownloadConfiguration());
        modelBuilder.ApplyConfiguration(new GenreLookupConfiguration());
        modelBuilder.ApplyConfiguration(new OnlineGenreCacheEntryConfiguration());
        modelBuilder.ApplyConfiguration(new ScrobbleConnectionConfiguration());
        modelBuilder.ApplyConfiguration(new ScrobbleQueueEntryConfiguration());
        modelBuilder.ApplyConfiguration(new SubsonicAccountConfiguration());
        modelBuilder.ApplyConfiguration(new LibraryIssueConfiguration());
        modelBuilder.ApplyConfiguration(new LibraryCheckConfiguration());
        modelBuilder.ApplyConfiguration(new RecapShareConfiguration());
        modelBuilder.ApplyConfiguration(new OwnAlbumConfiguration());
        modelBuilder.ApplyConfiguration(new OwnAlbumTrackConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizeOperationConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizeItemConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizeFileMoveConfiguration());
        modelBuilder.ApplyConfiguration(new DataUpgradeConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceKeyConfiguration());
        modelBuilder.ApplyConfiguration(new StreamingConnectionConfiguration());
        modelBuilder.ApplyConfiguration(new ReplacedPictureConfiguration());
        modelBuilder.ApplyConfiguration(new ReplacedLyricsFileConfiguration());
        modelBuilder.ApplyConfiguration(new TrashedFileConfiguration());
        modelBuilder.ApplyConfiguration(new ImportItemConfiguration());
        modelBuilder.ApplyConfiguration(new CdRipConfiguration());
        modelBuilder.ApplyConfiguration(new CdRipTrackConfiguration());
        modelBuilder.ApplyConfiguration(new WantedTrackConfiguration());
        modelBuilder.ApplyConfiguration(new WantedTrackMatchConfiguration());
        modelBuilder.ApplyConfiguration(new TrackDistinctionConfiguration());
        modelBuilder.ApplyConfiguration(new AutoOrganizeEntryConfiguration());
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SetSearchKeys();
        SetSortKeys();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        SetSearchKeys();
        SetSortKeys();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Sets the search keys (see <see cref="Texts.SearchKeys"/>) of the new artists, albums, tracks and aliases and of
    /// those whose name or title changed, so every way of saving them keeps the keys right. Bulk updates that change a
    /// name set the key themselves.
    /// </summary>
    private void SetSearchKeys()
    {
        foreach (EntityEntry entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            switch (entry.Entity)
            {
                case Artist artist when NeedsKey(entry, nameof(Artist.Name)):
                    artist.SearchKey = SearchKeys.Of(artist.Name) ?? string.Empty;
                    break;
                case Album album when NeedsKey(entry, nameof(Album.Title)):
                    album.SearchKey = SearchKeys.Of(album.Title) ?? string.Empty;
                    break;
                case Track track when NeedsKey(entry, nameof(Track.Title)):
                    track.SearchKey = SearchKeys.Of(track.Title) ?? string.Empty;
                    break;
                case ArtistAlias alias when NeedsKey(entry, nameof(ArtistAlias.Name)):
                    alias.SearchKey = SearchKeys.Of(alias.Name) ?? string.Empty;
                    break;
            }
        }

        static bool NeedsKey(EntityEntry entry, string nameProperty)
        {
            return entry.State == EntityState.Added || entry.Property(nameProperty).IsModified;
        }
    }

    /// <summary>
    /// Sets the sort groups (see <see cref="Texts.SortGroups"/>) of the new artists, albums, genres and moods and of
    /// those whose normalized name or title changed, and the normalized title and sort group of the new tracks and of
    /// those whose title changed, so the lists sort and group them by the same key however they are saved.
    /// </summary>
    private void SetSortKeys()
    {
        foreach (EntityEntry entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            switch (entry.Entity)
            {
                case Artist artist when Changed(entry, nameof(Artist.NormalizedName)):
                    artist.SortGroup = SortGroups.Of(artist.NormalizedName);
                    break;
                case Album album when Changed(entry, nameof(Album.NormalizedTitle)):
                    album.SortGroup = SortGroups.Of(album.NormalizedTitle);
                    break;
                case Genre genre when Changed(entry, nameof(Genre.NormalizedName)):
                    genre.SortGroup = SortGroups.Of(genre.NormalizedName);
                    break;
                case Mood mood when Changed(entry, nameof(Mood.NormalizedName)):
                    mood.SortGroup = SortGroups.Of(mood.NormalizedName);
                    break;
                case Track track when Changed(entry, nameof(Track.Title)):
                    track.NormalizedTitle = NameKeys.Of(track.Title) ?? string.Empty;
                    track.SortGroup = SortGroups.Of(track.NormalizedTitle);
                    break;
            }
        }

        static bool Changed(EntityEntry entry, string keyProperty)
        {
            return entry.State == EntityState.Added || entry.Property(keyProperty).IsModified;
        }
    }
}
