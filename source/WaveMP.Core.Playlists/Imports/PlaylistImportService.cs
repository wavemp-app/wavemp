using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Names;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.Imports;

internal sealed class PlaylistImportService(
    IPlaylistRepository playlists,
    IWantedTrackRepository wantedTracks,
    IPlaylistService playlistService,
    TimeProvider timeProvider,
    IOptions<PlaylistOptions> options,
    ILogger<PlaylistImportService> logger) : IPlaylistImportService
{
    /// <summary>
    /// How often an import is tried again when a song it found was removed or attached in the meantime.
    /// </summary>
    private const int Attempts = 3;

    private readonly ImportedSongResolver _resolver = new(wantedTracks, timeProvider);
    private readonly ImportedPlaylistStore _store = new(playlists, wantedTracks, playlistService, logger);

    public async Task<PlaylistImportPreview> PreviewAsync(
        byte[] content,
        string? fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        PlaylistOptions limits = options.Value;
        PlaylistFileResult file = PlaylistFileReader.Read(
            content,
            fileName,
            limits.MaxImportPlaylists,
            limits.MaxImportSongs);
        return await PreviewFileAsync(file, cancellationToken);
    }

    public Task<PlaylistImportPreview> PreviewAsync(
        PlaylistFileFormat format,
        IReadOnlyList<ImportedPlaylist> playlists,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlists);
        PlaylistOptions limits = options.Value;
        PlaylistFileResult file = PlaylistFileReader.Limit(
            format,
            playlists,
            limits.MaxImportPlaylists,
            limits.MaxImportSongs);
        return PreviewFileAsync(file, cancellationToken);
    }

    public async Task<PlaylistImportPreview> PreviewAsync(
        Guid userId,
        PlaylistFileFormat format,
        IReadOnlyList<ImportedPlaylist> imported,
        CancellationToken cancellationToken = default)
    {
        PlaylistImportPreview preview = await PreviewAsync(format, imported, cancellationToken);
        if (preview.Status != PlaylistFileStatus.Ok)
        {
            return preview;
        }

        IReadOnlyDictionary<ImportedPlaylistSource, LinkedPlaylistRow> linked = await LinkedAsync(
            userId,
            [.. preview.Playlists.Select(playlist => playlist.Playlist.Source).OfType<ImportedPlaylistSource>()],
            cancellationToken);
        return preview with
        {
            Playlists = [.. preview.Playlists.Select(playlist =>
                playlist.Playlist.Source is { } source && linked.TryGetValue(source, out LinkedPlaylistRow? existing)
                    ? playlist with { Playlist = playlist.Playlist with { Name = existing.Name }, Existing = existing }
                    : playlist)],
        };
    }

    public Task<IReadOnlyList<LinkedPlaylistRow>> ListLinkedAsync(
        Guid userId,
        PlaylistSource source,
        IReadOnlyCollection<string> sourceIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceIds);
        return playlists.ListLinkedAsync(userId, source, sourceIds, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid?>> FindLibraryTracksAsync(
        IReadOnlyList<ImportedSong> songs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(songs);
        List<(int Index, ImportedSong Song)> cleaned = [];
        for (int index = 0; index < songs.Count; index++)
        {
            if (ImportedPlaylistStore.Clean(songs[index]) is { } song)
            {
                cleaned.Add((index, song));
            }
        }

        var result = new Guid?[songs.Count];
        if (cleaned.Count == 0)
        {
            return result;
        }

        IReadOnlyList<SongResolution> resolved = await _resolver.ResolveAsync(
            [.. cleaned.Select(item => item.Song)],
            true,
            cancellationToken);
        for (int position = 0; position < cleaned.Count; position++)
        {
            if (resolved[position] is { Status: SongImportStatus.InLibrary, TrackId: { } trackId })
            {
                result[cleaned[position].Index] = trackId;
            }
        }

        return result;
    }

    public async Task<PlaylistImportResult> ImportAsync(
        Guid userId,
        IReadOnlyList<ImportedPlaylist> imported,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imported);
        PlaylistOptions limits = options.Value;
        if (imported.Count == 0 || imported.Any(playlist => playlist.Songs.Count == 0))
        {
            return PlaylistImportResult.Of(PlaylistImportStatus.Empty);
        }

        if (imported.Count > limits.MaxImportPlaylists
            || imported.Sum(playlist => playlist.Songs.Count) > limits.MaxImportSongs)
        {
            return PlaylistImportResult.Of(PlaylistImportStatus.TooLarge);
        }

        if (imported.Any(playlist => playlist.Songs.Count > limits.MaxEntries))
        {
            return PlaylistImportResult.Of(PlaylistImportStatus.Full, limits.MaxEntries);
        }

        List<(string Name, ImportedPlaylist Playlist)> named = [];
        foreach (ImportedPlaylist playlist in imported)
        {
            if (!PlaylistNames.TryNormalize(playlist.Name, out string name))
            {
                return PlaylistImportResult.Of(PlaylistImportStatus.InvalidName);
            }

            ImportedPlaylist cleaned = ImportedPlaylistStore.Clean(playlist);
            if (cleaned.Songs.Count != playlist.Songs.Count)
            {
                return PlaylistImportResult.Of(PlaylistImportStatus.InvalidSong);
            }

            if (cleaned.Source is { IsValid: false })
            {
                return PlaylistImportResult.Of(PlaylistImportStatus.InvalidSource);
            }

            named.Add((name, cleaned));
        }

        List<ImportedPlaylistSource> sources = [.. named
            .Select(item => item.Playlist.Source)
            .OfType<ImportedPlaylistSource>()];
        if (sources.Distinct().Count() != sources.Count)
        {
            return PlaylistImportResult.Of(PlaylistImportStatus.InvalidSource);
        }

        for (int attempt = 1; ; attempt++)
        {
            // The playlists earlier imports of the same sources created, which this one updates.
            IReadOnlyDictionary<ImportedPlaylistSource, LinkedPlaylistRow> linked = await LinkedAsync(
                userId,
                sources,
                cancellationToken);
            // Songs of the library by the path of their file or exactly by title, artist, album and duration.
            IReadOnlyList<SongResolution> resolved = await _resolver.ResolveAsync(
                [.. named.SelectMany(item => item.Playlist.Songs)],
                true,
                cancellationToken);
            PlaylistImportResult? result = await _store.StoreAsync(
                userId,
                named,
                resolved,
                linked,
                timeProvider.GetUtcNow(),
                cancellationToken);
            if (result is not null)
            {
                return result;
            }

            if (attempt == Attempts)
            {
                throw new InvalidOperationException(
                    "The songs of the import kept changing while it was stored; it was not stored.");
            }

            logger.LogInformation(
                "Songs or playlists of an import changed while it was stored; the import is tried again");
        }
    }

    private async Task<IReadOnlyDictionary<ImportedPlaylistSource, LinkedPlaylistRow>> LinkedAsync(
        Guid userId,
        IReadOnlyList<ImportedPlaylistSource> sources,
        CancellationToken cancellationToken)
    {
        Dictionary<ImportedPlaylistSource, LinkedPlaylistRow> linked = [];
        foreach (IGrouping<PlaylistSource, ImportedPlaylistSource> service in sources.GroupBy(source => source.Service))
        {
            IReadOnlyList<LinkedPlaylistRow> rows = await playlists.ListLinkedAsync(
                userId,
                service.Key,
                [.. service.Select(source => source.Id)],
                cancellationToken);
            foreach (LinkedPlaylistRow row in rows)
            {
                linked[new ImportedPlaylistSource(row.Source, row.SourceId)] = row;
            }
        }

        return linked;
    }

    private async Task<PlaylistImportPreview> PreviewFileAsync(
        PlaylistFileResult file,
        CancellationToken cancellationToken)
    {
        if (file.Status != PlaylistFileStatus.Ok || file.File is null)
        {
            return PlaylistImportPreview.Of(file.Status);
        }

        List<ImportedPlaylist> read = [.. file.File.Playlists.Select(ImportedPlaylistStore.Clean)];
        IReadOnlyList<SongResolution> resolved = await _resolver.ResolveAsync(
            [.. read.SelectMany(playlist => playlist.Songs)],
            true,
            cancellationToken);
        List<PreviewedPlaylist> previewed = [];
        int index = 0;
        foreach (ImportedPlaylist playlist in read)
        {
            previewed.Add(new PreviewedPlaylist(playlist, [.. resolved.Skip(index).Take(playlist.Songs.Count)]));
            index += playlist.Songs.Count;
        }

        return new PlaylistImportPreview(PlaylistFileStatus.Ok, file.File.Format, previewed);
    }
}
