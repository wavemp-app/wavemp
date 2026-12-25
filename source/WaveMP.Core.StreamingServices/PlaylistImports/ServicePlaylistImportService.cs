using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.AppleMusic.Models;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Spotify.Models;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Core.StreamingServices.YouTube.Models;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.StreamingServices.PlaylistImports;

internal sealed class ServicePlaylistImportService(
    ISpotifyRemote spotify,
    IAppleMusicLibrary appleMusic,
    IYouTubeLibrary youTube,
    IPlaylistImportService imports,
    IOptions<PlaylistOptions> options) : IServicePlaylistImportService
{
    public async Task<StreamingResult<ServicePlaylistPage>> ListSpotifyAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, ISpotifyRemote.MaxPageSize);
        StreamingResult<SpotifyAccount> account = await spotify.GetAccountAsync(userId, cancellationToken);
        if (!account.IsDone)
        {
            return account.As<ServicePlaylistPage>();
        }

        // The saved songs come first, so the playlists of Spotify are one place further back.
        List<ServicePlaylist> items = [];
        if (offset == 0)
        {
            StreamingResult<SpotifyPage<SpotifyTrack>> saved = await spotify.GetSavedTracksAsync(
                userId,
                0,
                1,
                cancellationToken);
            if (!saved.IsDone)
            {
                return saved.As<ServicePlaylistPage>();
            }

            items.Add(new ServicePlaylist(
                IServicePlaylistImportService.LikedSongsId,
                ServicePlaylistKind.LikedSongs,
                string.Empty,
                null,
                saved.Value.Total,
                null,
                true,
                null));
        }

        int spotifyOffset = Math.Max(0, offset - 1);
        int spotifyLimit = offset == 0 ? limit - 1 : limit;
        int? nextOffset = null;
        if (spotifyLimit > 0)
        {
            StreamingResult<SpotifyPage<SpotifyPlaylist>> page = await spotify.GetPlaylistsAsync(
                userId,
                spotifyOffset,
                spotifyLimit,
                cancellationToken);
            if (!page.IsDone)
            {
                return page.As<ServicePlaylistPage>();
            }

            string? accountId = account.Value.Id;
            items.AddRange(page.Value.Items.Select(playlist => new ServicePlaylist(
                playlist.Id,
                ServicePlaylistKind.Playlist,
                playlist.Name,
                playlist.Owner,
                playlist.TrackCount,
                playlist.Image?.ThumbnailUrl,
                playlist.Collaborative
                    || playlist.OwnerId is null
                    || accountId is null
                    || playlist.OwnerId == accountId,
                null)));
            nextOffset = spotifyOffset + spotifyLimit < page.Value.Total ? spotifyOffset + spotifyLimit + 1 : null;
        }
        else
        {
            nextOffset = 1;
        }

        IReadOnlyList<ServicePlaylist> linked = await LinkAsync(
            userId,
            PlaylistSource.Spotify,
            items,
            cancellationToken);
        return StreamingResult<ServicePlaylistPage>.Done(new ServicePlaylistPage(linked, nextOffset));
    }

    public async Task<StreamingResult<PlaylistImportPreview>> PreviewSpotifyAsync(
        Guid userId,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default)
    {
        if (TooMany(playlistIds) is { } tooMany)
        {
            return tooMany;
        }

        SongBudget budget = new(options.Value.MaxImportSongs);
        List<ImportedPlaylist> playlists = [];
        foreach (string id in playlistIds.Distinct(StringComparer.Ordinal))
        {
            string name = string.Empty;
            if (id != IServicePlaylistImportService.LikedSongsId)
            {
                StreamingResult<SpotifyPlaylist> playlist = await spotify.GetPlaylistAsync(
                    userId,
                    id,
                    cancellationToken);
                if (!playlist.IsDone)
                {
                    return playlist.As<PlaylistImportPreview>();
                }

                name = playlist.Value.Name;
            }

            List<ImportedSong> songs = [];
            for (int offset = 0; ;)
            {
                StreamingResult<SpotifyPage<SpotifyTrack>> page = id == IServicePlaylistImportService.LikedSongsId
                    ? await spotify.GetSavedTracksAsync(userId, offset, ISpotifyRemote.MaxPageSize, cancellationToken)
                    : await spotify.GetPlaylistSongsAsync(
                        userId,
                        id,
                        offset,
                        ISpotifyRemote.MaxPageSize,
                        cancellationToken);
                if (!page.IsDone)
                {
                    return page.As<PlaylistImportPreview>();
                }

                songs.AddRange(page.Value.Items.Select(SongOf));
                if (!budget.Take(page.Value.Items.Count))
                {
                    return TooLarge();
                }

                offset += ISpotifyRemote.MaxPageSize;
                if (offset >= page.Value.Total || !budget.TakePage())
                {
                    break;
                }
            }

            playlists.Add(new ImportedPlaylist(name, songs, new ImportedPlaylistSource(PlaylistSource.Spotify, id)));
        }

        return StreamingResult<PlaylistImportPreview>.Done(
            await imports.PreviewAsync(userId, PlaylistFileFormat.Spotify, playlists, cancellationToken));
    }

    public async Task<StreamingResult<ServicePlaylistPage>> ListAppleMusicAsync(
        Guid userId,
        string musicUserToken,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, IAppleMusicLibrary.MaxPageSize);
        StreamingResult<AppleMusicPage<AppleMusicLibraryPlaylist>> page = await appleMusic.GetPlaylistsAsync(
            musicUserToken,
            offset,
            limit,
            cancellationToken);
        if (!page.IsDone)
        {
            return page.As<ServicePlaylistPage>();
        }

        List<ServicePlaylist> items = [.. page.Value.Items.Select(playlist => new ServicePlaylist(
            playlist.Id,
            ServicePlaylistKind.Playlist,
            playlist.Name,
            null,
            null,
            playlist.ArtworkUrl,
            true,
            null))];
        return StreamingResult<ServicePlaylistPage>.Done(new ServicePlaylistPage(
            await LinkAsync(userId, PlaylistSource.AppleMusic, items, cancellationToken),
            page.Value.HasNext ? offset + limit : null));
    }

    public async Task<StreamingResult<PlaylistImportPreview>> PreviewAppleMusicAsync(
        Guid userId,
        string musicUserToken,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default)
    {
        if (TooMany(playlistIds) is { } tooMany)
        {
            return tooMany;
        }

        SongBudget budget = new(options.Value.MaxImportSongs);
        List<ImportedPlaylist> playlists = [];
        foreach (string id in playlistIds.Distinct(StringComparer.Ordinal))
        {
            StreamingResult<AppleMusicLibraryPlaylist> playlist = await appleMusic.GetPlaylistAsync(
                musicUserToken,
                id,
                cancellationToken);
            if (!playlist.IsDone)
            {
                return playlist.As<PlaylistImportPreview>();
            }

            List<ImportedSong> songs = [];
            for (int offset = 0; ;)
            {
                StreamingResult<AppleMusicPage<AppleMusicLibrarySong>> page = await appleMusic.GetPlaylistSongsAsync(
                    musicUserToken,
                    id,
                    offset,
                    IAppleMusicLibrary.MaxPageSize,
                    cancellationToken);
                if (!page.IsDone)
                {
                    return page.As<PlaylistImportPreview>();
                }

                songs.AddRange(page.Value.Items.Select(song => new ImportedSong(
                    song.Name,
                    song.Artist is { } artist ? [artist] : [],
                    song.Album,
                    song.Duration)));
                if (!budget.Take(page.Value.Items.Count))
                {
                    return TooLarge();
                }

                offset += IAppleMusicLibrary.MaxPageSize;
                if (!page.Value.HasNext || !budget.TakePage())
                {
                    break;
                }
            }

            playlists.Add(new ImportedPlaylist(
                playlist.Value.Name,
                songs,
                new ImportedPlaylistSource(PlaylistSource.AppleMusic, id)));
        }

        return StreamingResult<PlaylistImportPreview>.Done(
            await imports.PreviewAsync(userId, PlaylistFileFormat.AppleMusic, playlists, cancellationToken));
    }

    public async Task<StreamingResult<ServicePlaylistPage>> ListYouTubeAsync(
        Guid userId,
        string? pageToken,
        int limit,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, IYouTubeLibrary.MaxPageSize);
        List<ServicePlaylist> items = [];
        if (string.IsNullOrEmpty(pageToken))
        {
            // The liked music comes first; YouTube names the liked videos only to the owner of the account.
            StreamingResult<YouTubeAccount> account = await youTube.GetAccountAsync(userId, cancellationToken);
            if (!account.IsDone)
            {
                return account.As<ServicePlaylistPage>();
            }

            if (account.Value.LikesPlaylistId is not null)
            {
                items.Add(new ServicePlaylist(
                    IServicePlaylistImportService.LikedSongsId,
                    ServicePlaylistKind.LikedSongs,
                    string.Empty,
                    null,
                    null,
                    null,
                    true,
                    null));
            }
        }

        StreamingResult<YouTubePage<YouTubePlaylist>> page = await youTube.GetPlaylistsAsync(
            userId,
            pageToken,
            limit,
            cancellationToken);
        if (!page.IsDone)
        {
            return page.As<ServicePlaylistPage>();
        }

        items.AddRange(page.Value.Items
            .Where(playlist => playlist.Id != IServicePlaylistImportService.LikedSongsId)
            .Select(playlist => new ServicePlaylist(
                playlist.Id,
                ServicePlaylistKind.Playlist,
                playlist.Name,
                playlist.Owner,
                playlist.ItemCount,
                playlist.ThumbnailUrl,
                true,
                null)));
        return StreamingResult<ServicePlaylistPage>.Done(new ServicePlaylistPage(
            await LinkAsync(userId, PlaylistSource.YouTube, items, cancellationToken),
            null,
            page.Value.NextPageToken));
    }

    public async Task<StreamingResult<PlaylistImportPreview>> PreviewYouTubeAsync(
        Guid userId,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default)
    {
        if (TooMany(playlistIds) is { } tooMany)
        {
            return tooMany;
        }

        SongBudget budget = new(options.Value.MaxImportSongs);
        List<ImportedPlaylist> playlists = [];
        foreach (string id in playlistIds.Distinct(StringComparer.Ordinal))
        {
            bool liked = id == IServicePlaylistImportService.LikedSongsId;
            string name = string.Empty;
            string playlistId = id;
            if (liked)
            {
                StreamingResult<YouTubeAccount> account = await youTube.GetAccountAsync(userId, cancellationToken);
                if (!account.IsDone)
                {
                    return account.As<PlaylistImportPreview>();
                }

                if (account.Value.LikesPlaylistId is not { } likes)
                {
                    return StreamingResult<PlaylistImportPreview>.Failed(StreamingStatus.NotFound);
                }

                playlistId = likes;
            }
            else
            {
                StreamingResult<YouTubePlaylist> playlist = await youTube.GetPlaylistAsync(
                    userId,
                    id,
                    cancellationToken);
                if (!playlist.IsDone)
                {
                    return playlist.As<PlaylistImportPreview>();
                }

                name = playlist.Value.Name;
            }

            List<ImportedSong> songs = [];
            for (string? pageToken = null; ;)
            {
                StreamingResult<YouTubePage<YouTubeVideo>> page = await youTube.GetPlaylistVideosAsync(
                    userId,
                    playlistId,
                    pageToken,
                    cancellationToken);
                if (!page.IsDone)
                {
                    return page.As<PlaylistImportPreview>();
                }

                // The liked videos of an account are any videos; its liked music are those of the category Music.
                YouTubeVideo[] videos = [.. page.Value.Items.Where(video => !liked || video.IsMusic)];
                songs.AddRange(videos.Select(YouTubeSongs.SongOf));
                if (!budget.Take(videos.Length))
                {
                    return TooLarge();
                }

                pageToken = page.Value.NextPageToken;
                if (pageToken is null || !budget.TakePage())
                {
                    break;
                }
            }

            playlists.Add(new ImportedPlaylist(name, songs, new ImportedPlaylistSource(PlaylistSource.YouTube, id)));
        }

        return StreamingResult<PlaylistImportPreview>.Done(
            await imports.PreviewAsync(userId, PlaylistFileFormat.YouTube, playlists, cancellationToken));
    }

    private static ImportedSong SongOf(SpotifyTrack track)
    {
        return new ImportedSong(
            track.Name,
            track.Artists,
            track.Album,
            track.Duration > TimeSpan.Zero ? track.Duration : null,
            null,
            track.Isrc);
    }

    private StreamingResult<PlaylistImportPreview>? TooMany(IReadOnlyList<string> playlistIds)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);
        return playlistIds.Distinct(StringComparer.Ordinal).Count() > options.Value.MaxImportPlaylists
            ? TooLarge()
            : null;
    }

    private static StreamingResult<PlaylistImportPreview> TooLarge()
    {
        return StreamingResult<PlaylistImportPreview>.Done(PlaylistImportPreview.Of(PlaylistFileStatus.TooLarge));
    }

    /// <summary>
    /// The playlists with the playlists of the profile earlier imports of them created.
    /// </summary>
    private async Task<IReadOnlyList<ServicePlaylist>> LinkAsync(
        Guid userId,
        PlaylistSource source,
        IReadOnlyList<ServicePlaylist> items,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<LinkedPlaylistRow> linked = await imports.ListLinkedAsync(
            userId,
            source,
            [.. items.Select(item => item.Id)],
            cancellationToken);
        var byId = linked.ToDictionary(row => row.SourceId, StringComparer.Ordinal);
        return [.. items.Select(item => item with { Imported = byId.GetValueOrDefault(item.Id) })];
    }

    /// <summary>
    /// The songs and pages an import may still read: no more songs than an import takes, and no more pages than
    /// those songs fill (with one page more per playlist for pages of items that are no songs).
    /// </summary>
    private sealed class SongBudget(int maxSongs)
    {
        private int _songs = maxSongs;
        private int _pages = (maxSongs / 50) + 100;

        public bool Take(int songs)
        {
            _songs -= songs;
            return _songs >= 0;
        }

        public bool TakePage()
        {
            return --_pages > 0;
        }
    }
}
