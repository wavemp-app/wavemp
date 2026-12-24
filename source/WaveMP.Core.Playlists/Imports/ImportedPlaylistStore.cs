using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Matches;
using WaveMP.Core.Playlists.Names;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Stores the playlists of an import with the songs as an <see cref="ImportedSongResolver"/> found them, all or none:
/// a song of the library by its track, any other as a wanted song (new ones are created), and the similar songs of
/// the library of the wanted songs for the admin to decide on. A playlist of a source an earlier import created is
/// updated instead of created.
/// </summary>
internal sealed class ImportedPlaylistStore(
    IPlaylistRepository playlists,
    IWantedTrackRepository wantedTracks,
    IPlaylistService playlistService,
    ILogger logger)
{
    /// <summary>
    /// Creates the playlists for the profile, or updates those of the same source; <c>null</c> if a song it found was
    /// removed or attached in the meantime, or a playlist to update was removed (or one of the same source created),
    /// then nothing is stored and the songs and playlists are to be found again.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="named">The playlists with their valid names and cleaned songs.</param>
    /// <param name="resolved">What to do with each song of all playlists, in their order.</param>
    /// <param name="linked">The playlists of the profile earlier imports of the same sources created.</param>
    /// <param name="now">The time of the import.</param>
    /// <param name="cancellationToken">Aborts the import.</param>
    public async Task<PlaylistImportResult?> StoreAsync(
        Guid userId,
        IReadOnlyList<(string Name, ImportedPlaylist Playlist)> named,
        IReadOnlyList<SongResolution> resolved,
        IReadOnlyDictionary<ImportedPlaylistSource, LinkedPlaylistRow> linked,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        now = TruncateToMicroseconds(now);
        Dictionary<Guid, WantedTrack> created = [];
        List<PlaylistImport> imports = [];
        List<(Guid PlaylistId, int InLibrary, int Wanted, bool Updated)> counts = [];
        int index = 0;
        foreach ((string name, ImportedPlaylist playlist) in named)
        {
            LinkedPlaylistRow? existing = playlist.Source is { } source ? linked.GetValueOrDefault(source) : null;
            Playlist entity = new()
            {
                Id = existing?.Id ?? Guid.CreateVersion7(now),
                UserId = userId,
                Name = name,
                NormalizedName = PlaylistNames.ToNormalized(name),
                Source = playlist.Source?.Service,
                SourceId = playlist.Source?.Id,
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

            imports.Add(new PlaylistImport(entity, entries, existing is not null));
            counts.Add((entity.Id, inLibrary, entries.Count - inLibrary, existing is not null));
        }

        PlaylistEntryChange change = await playlists.CreateImportedAsync(
            imports,
            [.. created.Values],
            cancellationToken);
        if (change.Status is PlaylistEntryChangeStatus.TrackNotFound or PlaylistEntryChangeStatus.PlaylistNotFound)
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
            .Take(index)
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
        foreach ((Guid playlistId, int inLibrary, int wanted, bool updated) in counts)
        {
            PlaylistItem? item = await playlistService.GetAsync(userId, playlistId, cancellationToken);
            if (item is not null)
            {
                results.Add(new ImportedPlaylistResult(item, inLibrary, wanted, updated));
            }
        }

        logger.LogInformation(
            "{Playlists} playlists imported ({Updated} of them updated) with {Songs} songs, {Wanted} new wanted songs",
            imports.Count,
            imports.Count(import => import.Replaces),
            index,
            created.Count);
        return new PlaylistImportResult(PlaylistImportStatus.Ok, results);
    }

    /// <summary>
    /// The song with its texts cleaned like tags and cut to the length of the library; the artists without empty
    /// names. A song whose title has no content is left out.
    /// </summary>
    public static ImportedPlaylist Clean(ImportedPlaylist playlist)
    {
        return playlist with { Songs = [.. playlist.Songs.Select(Clean).OfType<ImportedSong>()] };
    }

    /// <summary>
    /// The song with its texts cleaned like tags and cut to the length of the library; <c>null</c> if its title has
    /// no content.
    /// </summary>
    public static ImportedSong? Clean(ImportedSong song)
    {
        string? title = Cut(ImportTexts.Clean(song.Title));
        if (title is null || NameKeys.Of(title) is null)
        {
            return null;
        }

        return song with
        {
            Title = title,
            Artists = [.. song.Artists.Select(artist => Cut(ImportTexts.Clean(artist))).OfType<string>()],
            Album = Cut(ImportTexts.Clean(song.Album)),
            Duration = song.Duration is { } duration && duration > TimeSpan.Zero ? duration : null,
            Isrc = Isrcs.Normalize(song.Isrc),
        };
    }

    private static WantedTrack WantedOf(Guid id, ImportedSong song, DateTimeOffset now)
    {
        var keys = SongKeys.Of(new SongValues(song.Title, song.Artists, song.Album, song.Duration));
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
