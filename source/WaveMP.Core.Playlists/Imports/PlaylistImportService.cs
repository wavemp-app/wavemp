using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Metadata.Matches;
using WaveMP.Core.Playlists.Names;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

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
        if (file.Status != PlaylistFileStatus.Ok || file.File is null)
        {
            return PlaylistImportPreview.Of(file.Status);
        }

        List<ImportedPlaylist> read = [.. file.File.Playlists.Select(Clean)];
        IReadOnlyList<SongResolution> resolved = await ResolveAsync(
            [.. read.SelectMany(playlist => playlist.Songs)],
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

            ImportedPlaylist cleaned = Clean(playlist);
            if (cleaned.Songs.Count != playlist.Songs.Count)
            {
                return PlaylistImportResult.Of(PlaylistImportStatus.InvalidSong);
            }

            named.Add((name, cleaned));
        }

        for (int attempt = 1; ; attempt++)
        {
            PlaylistImportResult? result = await TryImportAsync(userId, named, cancellationToken);
            if (result is not null)
            {
                return result;
            }

            if (attempt == Attempts)
            {
                throw new InvalidOperationException(
                    "The songs of the import kept changing while it was stored; it was not stored.");
            }

            logger.LogInformation("Songs of an import changed while it was stored; the import is tried again");
        }
    }

    /// <summary>
    /// Finds the songs and stores the playlists; <c>null</c> if a song it found was removed or attached meanwhile.
    /// </summary>
    private async Task<PlaylistImportResult?> TryImportAsync(
        Guid userId,
        List<(string Name, ImportedPlaylist Playlist)> named,
        CancellationToken cancellationToken)
    {
        List<ImportedSong> songs = [.. named.SelectMany(item => item.Playlist.Songs)];
        IReadOnlyList<SongResolution> resolved = await ResolveAsync(songs, cancellationToken);
        DateTimeOffset now = TruncateToMicroseconds(timeProvider.GetUtcNow());

        Dictionary<Guid, WantedTrack> created = [];
        List<PlaylistImport> imports = [];
        List<(Guid PlaylistId, int InLibrary, int Wanted)> counts = [];
        int index = 0;
        foreach ((string name, ImportedPlaylist playlist) in named)
        {
            Playlist entity = new()
            {
                Id = Guid.CreateVersion7(now),
                UserId = userId,
                Name = name,
                NormalizedName = PlaylistNames.ToNormalized(name),
                CreatedAt = now,
                UpdatedAt = now,
            };
            List<PlaylistImportEntry> entries = [];
            int inLibrary = 0;
            foreach (ImportedSong song in playlist.Songs)
            {
                SongResolution resolution = resolved[index++];
                if (resolution.Status == SongImportStatus.InLibrary)
                {
                    inLibrary++;
                    entries.Add(new PlaylistImportEntry(resolution.TrackId, null));
                    continue;
                }

                Guid wantedId = resolution.WantedTrackId!.Value;
                if (resolution.Status == SongImportStatus.Missing && !created.ContainsKey(wantedId))
                {
                    created[wantedId] = WantedOf(wantedId, song, now);
                }

                entries.Add(new PlaylistImportEntry(null, wantedId));
            }

            imports.Add(new PlaylistImport(entity, entries));
            counts.Add((entity.Id, inLibrary, entries.Count - inLibrary));
        }

        PlaylistEntryChange change = await playlists.CreateImportedAsync(
            imports,
            [.. created.Values],
            cancellationToken);
        if (change.Status == PlaylistEntryChangeStatus.TrackNotFound)
        {
            return null;
        }

        if (change.Status != PlaylistEntryChangeStatus.Done)
        {
            throw new InvalidOperationException($"The import was not stored: {change.Status}.");
        }

        // The similar songs of the library, for the admin to decide on. Wanted songs the library has meanwhile, or
        // that are gone again, are skipped by the repository.
        List<WantedTrackMatchRow> matches = [.. resolved
            .Where(resolution => resolution.Status != SongImportStatus.InLibrary)
            .SelectMany(resolution => resolution.PossibleTrackIds.Select(possible => new WantedTrackMatchRow(
                resolution.WantedTrackId!.Value,
                possible.TrackId,
                possible.Score,
                now)))
            .DistinctBy(match => (match.WantedTrackId, match.TrackId))];
        if (matches.Count > 0)
        {
            await wantedTracks.AddMatchesAsync(matches, cancellationToken);
        }

        List<ImportedPlaylistResult> results = [];
        foreach ((Guid playlistId, int inLibrary, int wanted) in counts)
        {
            PlaylistItem? item = await playlistService.GetAsync(userId, playlistId, cancellationToken);
            if (item is not null)
            {
                results.Add(new ImportedPlaylistResult(item, inLibrary, wanted));
            }
        }

        logger.LogInformation(
            "{Playlists} playlists imported with {Songs} songs, {Wanted} new wanted songs",
            imports.Count,
            resolved.Count,
            created.Count);
        return new PlaylistImportResult(PlaylistImportStatus.Ok, results);
    }

    /// <summary>
    /// What the import does with each song, in their order: the song of the library it is (by the path of its file or
    /// exactly by title, artist, album and duration), else the wanted song it is already, else a new wanted song
    /// (the same one for the same song within the import) with the similar songs of the library.
    /// </summary>
    private async Task<IReadOnlyList<SongResolution>> ResolveAsync(
        IReadOnlyList<ImportedSong> songs,
        CancellationToken cancellationToken)
    {
        List<SongKeys> keys = [.. songs.Select(song => SongKeys.Of(ValuesOf(song)))];
        string[] titleKeys = [.. keys.SelectMany(key => key.Titles).Distinct(StringComparer.Ordinal)];
        string[] artistKeys = [.. keys.SelectMany(key => key.Artists).Distinct(StringComparer.Ordinal)];

        IReadOnlyList<LibrarySongRow> library = await wantedTracks.ListLibrarySongsAsync(
            titleKeys,
            artistKeys,
            cancellationToken);
        List<(LibrarySongRow Song, SongKeys Keys)> librarySongs = [.. library.Select(song => (song, SongKeys.Of(
            new SongValues(song.Title, song.Artists, song.Album, song.Duration))))];
        ILookup<string, (LibrarySongRow Song, SongKeys Keys)> byTitle = librarySongs
            .SelectMany(item => item.Keys.Titles.Select(title => (title, item)))
            .ToLookup(pair => pair.title, pair => pair.item, StringComparer.Ordinal);
        ILookup<string, (LibrarySongRow Song, SongKeys Keys)> byArtist = librarySongs
            .SelectMany(item => item.Keys.Artists.Select(artist => (artist, item)))
            .ToLookup(pair => pair.artist, pair => pair.item, StringComparer.Ordinal);

        IReadOnlyList<WantedTrackRow> wanted = await wantedTracks.ListByTitleKeysAsync(titleKeys, cancellationToken);
        List<(Guid Id, SongKeys Keys, DateTimeOffset CreatedAt)> known = [.. wanted.Select(row => (
            row.Id,
            SongKeys.Of(new SongValues(row.Title, row.Artist is null ? [] : [row.Artist], row.Album, row.Duration)),
            row.CreatedAt))];

        string[] fileNames = [.. songs
            .Select(song => song.Path is null ? null : ImportedSongPaths.FileNameOf(song.Path))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
        IReadOnlyList<LibraryFileRow> files = fileNames.Length == 0
            ? []
            : await wantedTracks.ListTrackFilesByNamesAsync(fileNames, cancellationToken);

        List<(Guid Id, SongKeys Keys, string Identity)> added = [];
        List<SongResolution> result = [];
        for (int index = 0; index < songs.Count; index++)
        {
            ImportedSong song = songs[index];
            SongKeys songKeys = keys[index];
            if (song.Path is { } path && files.Count > 0 && ImportedSongPaths.Find(path, files) is { } fileTrack)
            {
                result.Add(new SongResolution(SongImportStatus.InLibrary, fileTrack, null, []));
                continue;
            }

            IEnumerable<(LibrarySongRow Song, SongKeys Keys)> candidates = songKeys.Titles
                .SelectMany(title => byTitle[title])
                .Concat(songKeys.Artists.SelectMany(artist => byArtist[artist]))
                .DistinctBy(item => item.Song.TrackId);
            SongChoice<(LibrarySongRow Song, SongKeys Keys)> choice = SongMatcher.Best(
                songKeys,
                candidates,
                item => item.Keys,
                item => item.Song.HasAudio);
            if (choice.HasExact)
            {
                result.Add(new SongResolution(SongImportStatus.InLibrary, choice.Exact.Song.TrackId, null, []));
                continue;
            }

            List<(Guid TrackId, int Score)> possible = [.. choice.Possible
                .Select(item => (item.Song.Song.TrackId, item.Score))];
            Guid? existing = known
                .Where(item => SongMatcher.Compare(item.Keys, songKeys).Kind == SongMatchKind.Exact)
                .OrderBy(item => item.CreatedAt)
                .ThenBy(item => item.Id)
                .Select(item => (Guid?)item.Id)
                .FirstOrDefault();
            if (existing is { } wantedId)
            {
                result.Add(new SongResolution(SongImportStatus.Wanted, null, wantedId, possible));
                continue;
            }

            // The same song twice in one import is one wanted song: exactly the same, or the same values without
            // artist (which never match exactly).
            string identity = IdentityOf(songKeys);
            Guid? same = added
                .Where(item => item.Identity == identity
                    || SongMatcher.Compare(item.Keys, songKeys).Kind == SongMatchKind.Exact)
                .Select(item => (Guid?)item.Id)
                .FirstOrDefault();
            Guid id = same ?? Guid.CreateVersion7(timeProvider.GetUtcNow());
            if (same is null)
            {
                added.Add((id, songKeys, identity));
            }

            result.Add(new SongResolution(SongImportStatus.Missing, null, id, possible));
        }

        return result;
    }

    private static string IdentityOf(SongKeys keys)
    {
        return string.Join(
            '\u001f',
            keys.Title,
            string.Join('\u001e', keys.Artists.Order(StringComparer.Ordinal)),
            keys.Album ?? string.Empty,
            keys.Duration is { } duration
                ? ((long)duration.TotalSeconds).ToString(CultureInfo.InvariantCulture)
                : string.Empty);
    }

    private static SongValues ValuesOf(ImportedSong song)
    {
        return new SongValues(song.Title, song.Artists, song.Album, song.Duration);
    }

    private static WantedTrack WantedOf(Guid id, ImportedSong song, DateTimeOffset now)
    {
        var keys = SongKeys.Of(ValuesOf(song));
        string? artist = song.Artists.Count == 0 ? null : Cut(string.Join(", ", song.Artists));
        return new WantedTrack
        {
            Id = id,
            Title = Cut(song.Title)!,
            Artist = artist,
            Album = Cut(song.Album),
            Duration = song.Duration,
            TitleKey = Cut(keys.Title) ?? string.Empty,
            ArtistKey = Cut(NameKeys.Of(song.Artists.FirstOrDefault())),
            CreatedAt = now,
        };
    }

    /// <summary>
    /// The song with its texts cleaned like tags and cut to the length of the library; the artists without empty
    /// names. A song whose title has no content is left out.
    /// </summary>
    private static ImportedPlaylist Clean(ImportedPlaylist playlist)
    {
        return playlist with
        {
            Songs = [.. playlist.Songs
                .Select(song => (Song: song, Title: Cut(ImportTexts.Clean(song.Title))))
                .Where(item => item.Title is not null && NameKeys.Of(item.Title) is not null)
                .Select(item => item.Song with
                {
                    Title = item.Title!,
                    Artists = [.. item.Song.Artists.Select(artist => Cut(ImportTexts.Clean(artist))).OfType<string>()],
                    Album = Cut(ImportTexts.Clean(item.Song.Album)),
                    Duration = item.Song.Duration is { } duration && duration > TimeSpan.Zero ? duration : null,
                })],
        };
    }

    private static string? Cut(string? text)
    {
        if (text is null || text.Length <= WantedTrack.TextMaxLength)
        {
            return text;
        }

        int length = char.IsHighSurrogate(text[WantedTrack.TextMaxLength - 1])
            ? WantedTrack.TextMaxLength - 1
            : WantedTrack.TextMaxLength;
        return text[..length];
    }

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
    {
        return new DateTimeOffset(value.Ticks - (value.Ticks % TimeSpan.TicksPerMicrosecond), value.Offset);
    }
}
