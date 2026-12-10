using WaveMP.Core.Metadata.Matches;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.WantedTracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class WantedTrackMappingExtensions
{
    public static WantedTrackSummaryDto ToSummaryDto(this WantedTrackRow row)
    {
        return new WantedTrackSummaryDto
        {
            Id = row.Id,
            Title = row.Title,
            Artist = row.Artist,
            Album = row.Album,
            DurationMilliseconds = Milliseconds(row.Duration),
            Declined = row.DeclinedAt is not null,
        };
    }

    public static WantedTrackDto ToDto(this WantedTrackItem item)
    {
        return new WantedTrackDto
        {
            Id = item.Track.Id,
            Title = item.Track.Title,
            Artist = item.Track.Artist,
            Album = item.Track.Album,
            DurationMilliseconds = Milliseconds(item.Track.Duration),
            CreatedAt = item.Track.CreatedAt,
            DeclinedAt = item.Track.DeclinedAt,
            Wishes = [.. item.Wishes.Select(wish => new WantedTrackWishDto
            {
                UserId = wish.UserId,
                UserName = wish.UserName,
                PlaylistId = wish.PlaylistId,
                PlaylistName = wish.PlaylistName,
                AddedAt = wish.AddedAt,
            })],
            Profiles = [.. item.Profiles.Select(profile => new WantedTrackProfileDto
            {
                UserId = profile.UserId,
                UserName = profile.UserName,
                Playlists = [.. profile.Playlists.Select(playlist => new PlaylistReferenceDto
                {
                    Id = playlist.Id,
                    Name = playlist.Name,
                })],
            })],
            PossibleMatches = [.. item.Matches.Select(match => new WantedTrackPossibleMatchDto
            {
                Track = match.Song.ToDto(),
                Score = match.Score,
                FoundAt = match.FoundAt,
                Comparison = match.Comparison.ToDto(),
            })],
        };
    }

    public static SongComparisonDto ToDto(this SongComparison comparison)
    {
        return new SongComparisonDto
        {
            Title = comparison.Title.ToDto(),
            Artist = comparison.Artist.ToDto(),
            Album = comparison.Album.ToDto(),
            Duration = comparison.Duration.ToDto(),
        };
    }

    public static FieldAgreementDto ToDto(this SongFieldAgreement agreement)
    {
        return agreement switch
        {
            SongFieldAgreement.Same => FieldAgreementDto.Same,
            SongFieldAgreement.Different => FieldAgreementDto.Different,
            _ => FieldAgreementDto.Unknown,
        };
    }

    public static LibrarySongDto ToDto(this LibrarySongRow song)
    {
        return new LibrarySongDto
        {
            Id = song.TrackId,
            Title = song.Title,
            Artists = song.Artists,
            Album = song.Album,
            DurationMilliseconds = Milliseconds(song.Duration),
            HasAudio = song.HasAudio,
        };
    }

    public static WantedTrackState ToEntity(this WantedTrackStateDto state)
    {
        return state switch
        {
            WantedTrackStateDto.Wanted => WantedTrackState.Wanted,
            WantedTrackStateDto.Declined => WantedTrackState.Declined,
            WantedTrackStateDto.PossibleMatches => WantedTrackState.PossibleMatches,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown state."),
        };
    }

    public static WantedTrackSortField ToEntity(this WantedTrackSortDto sort)
    {
        return sort switch
        {
            WantedTrackSortDto.CreatedAt => WantedTrackSortField.CreatedAt,
            WantedTrackSortDto.Title => WantedTrackSortField.Title,
            WantedTrackSortDto.Artist => WantedTrackSortField.Artist,
            WantedTrackSortDto.Wishes => WantedTrackSortField.Wishes,
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, "Unknown sort key."),
        };
    }

    public static PlaylistImportPreviewDto ToDto(this PlaylistImportPreview preview)
    {
        return new PlaylistImportPreviewDto
        {
            Format = preview.Format switch
            {
                PlaylistFileFormat.M3u => PlaylistFileFormatDto.M3u,
                PlaylistFileFormat.Csv => PlaylistFileFormatDto.Csv,
                PlaylistFileFormat.AppleMusicLibrary => PlaylistFileFormatDto.AppleMusicLibrary,
                _ => throw new ArgumentOutOfRangeException(nameof(preview), preview.Format, "Unknown format."),
            },
            Playlists = [.. preview.Playlists.Select(playlist => new PreviewedPlaylistDto
            {
                Name = playlist.Playlist.Name,
                Songs = [.. playlist.Playlist.Songs.Zip(playlist.Songs, (song, resolution) => new PreviewedSongDto
                {
                    Title = song.Title,
                    Artists = song.Artists,
                    Album = song.Album,
                    DurationMilliseconds = Milliseconds(song.Duration),
                    Path = song.Path,
                    Status = resolution.Status switch
                    {
                        SongImportStatus.InLibrary => ImportSongStatusDto.InLibrary,
                        SongImportStatus.Wanted => ImportSongStatusDto.Wanted,
                        _ => ImportSongStatusDto.Missing,
                    },
                    TrackId = resolution.TrackId,
                    PossibleMatchCount = resolution.PossibleTrackIds.Count,
                })],
                SongCount = playlist.Songs.Count,
                InLibraryCount = playlist.InLibraryCount,
                WantedCount = playlist.WantedCount,
                PossibleMatchCount = playlist.PossibleMatchCount,
            })],
        };
    }

    public static ImportedPlaylist ToEntity(this ImportPlaylistDto playlist)
    {
        return new ImportedPlaylist(
            playlist.Name,
            [.. playlist.Songs.Select(song => new ImportedSong(
                song.Title,
                song.Artists ?? [],
                song.Album,
                song.DurationMilliseconds is { } milliseconds and > 0
                    ? TimeSpan.FromMilliseconds(milliseconds)
                    : null,
                song.Path))]);
    }

    public static PlaylistImportDto ToDto(this PlaylistImportResult result)
    {
        return new PlaylistImportDto
        {
            Playlists = [.. result.Playlists.Select(item => new ImportedPlaylistDto
            {
                Playlist = item.Playlist.ToDto(),
                InLibraryCount = item.InLibrary,
                WantedCount = item.Wanted,
            })],
        };
    }

    private static long? Milliseconds(TimeSpan? duration)
    {
        return duration is { } value ? (long)Math.Round(value.TotalMilliseconds) : null;
    }
}
