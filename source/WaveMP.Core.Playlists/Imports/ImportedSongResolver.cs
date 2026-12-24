using System.Globalization;
using WaveMP.Core.Metadata.Matches;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Finds the songs of an import in the library: by the path of their file, else exactly by title, artist, duration
/// and, if asked for, album (see <see cref="SongMatcher"/>). A song the library does not have is the wanted song of an
/// earlier import, else a new wanted song, the same one for the same song within the import, with the similar songs
/// of the library. Nothing is stored.
/// </summary>
internal sealed class ImportedSongResolver(IWantedTrackRepository wantedTracks, TimeProvider timeProvider)
{
    /// <summary>
    /// What the import does with each song, in their order.
    /// </summary>
    /// <param name="songs">The cleaned songs.</param>
    /// <param name="matchAlbums">Whether the album must agree as well for a song of the library; without, title,
    /// artist and duration decide. Wanted songs always compare their albums.</param>
    /// <param name="cancellationToken">Aborts the reading.</param>
    public async Task<IReadOnlyList<SongResolution>> ResolveAsync(
        IReadOnlyList<ImportedSong> songs,
        bool matchAlbums,
        CancellationToken cancellationToken)
    {
        List<SongKeys> keys = [.. songs.Select(song => SongKeys.Of(ValuesOf(song)))];
        List<SongKeys> matchKeys = matchAlbums
            ? keys
            : [.. songs.Select(song => SongKeys.Of(ValuesOf(song) with { Album = null }))];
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
        // An exact match needs the same title, so only the wanted songs of the same title are compared.
        ILookup<string, (Guid Id, SongKeys Keys, DateTimeOffset CreatedAt)> knownByTitle = known
            .SelectMany(item => item.Keys.Titles.Select(title => (title, item)))
            .ToLookup(pair => pair.title, pair => pair.item, StringComparer.Ordinal);

        string[] fileNames = [.. songs
            .Select(song => song.Path is null ? null : ImportedSongPaths.FileNameOf(song.Path))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
        IReadOnlyList<LibraryFileRow> files = fileNames.Length == 0
            ? []
            : await wantedTracks.ListTrackFilesByNamesAsync(fileNames, cancellationToken);

        List<(Guid Id, SongKeys Keys)> added = [];
        Dictionary<string, int> addedByIdentity = new(StringComparer.Ordinal);
        Dictionary<string, List<int>> addedByTitle = new(StringComparer.Ordinal);
        List<SongResolution> result = [];
        for (int index = 0; index < songs.Count; index++)
        {
            ImportedSong song = songs[index];
            SongKeys songKeys = keys[index];
            SongKeys songMatchKeys = matchKeys[index];
            if (song.Path is { } path && files.Count > 0 && ImportedSongPaths.Find(path, files) is { } fileTrack)
            {
                result.Add(new SongResolution(SongImportStatus.InLibrary, fileTrack, null, []));
                continue;
            }

            IEnumerable<(LibrarySongRow Song, SongKeys Keys)> candidates = songMatchKeys.Titles
                .SelectMany(title => byTitle[title])
                .Concat(songMatchKeys.Artists.SelectMany(artist => byArtist[artist]))
                .DistinctBy(item => item.Song.TrackId);
            SongChoice<(LibrarySongRow Song, SongKeys Keys)> choice = SongMatcher.Best(
                songMatchKeys,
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
            Guid? existing = songKeys.Titles
                .SelectMany(title => knownByTitle[title])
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
            // artist (which never match exactly). The first of them counts.
            string identity = IdentityOf(songKeys);
            int? same = songKeys.Titles
                .SelectMany(title => addedByTitle.GetValueOrDefault(title) ?? [])
                .Where(position => SongMatcher.Compare(added[position].Keys, songKeys).Kind == SongMatchKind.Exact)
                .Concat(addedByIdentity.TryGetValue(identity, out int byIdentity) ? [byIdentity] : [])
                .Select(position => (int?)position)
                .Min();
            Guid id;
            if (same is { } position)
            {
                id = added[position].Id;
            }
            else
            {
                id = Guid.CreateVersion7(timeProvider.GetUtcNow());
                addedByIdentity.TryAdd(identity, added.Count);
                foreach (string title in songKeys.Titles)
                {
                    if (!addedByTitle.TryGetValue(title, out List<int>? positions))
                    {
                        positions = [];
                        addedByTitle[title] = positions;
                    }

                    positions.Add(added.Count);
                }

                added.Add((id, songKeys));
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
}
