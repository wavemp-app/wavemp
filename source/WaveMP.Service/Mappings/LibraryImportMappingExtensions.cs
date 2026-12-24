using WaveMP.Core.Playlists.LibraryImports;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class LibraryImportMappingExtensions
{
    public static LibraryImportDto ToDto(this LibraryImportSummary summary)
    {
        return new LibraryImportDto
        {
            SongCount = summary.SongCount,
            MatchedCount = summary.MatchedCount,
            UnmatchedCount = summary.UnmatchedCount,
            UnmatchedSongs = [.. summary.UnmatchedSongs.Select(song => new LibraryImportSongDto
            {
                Title = song.Title,
                Artists = song.Artists,
                Album = song.Album,
                DurationMilliseconds = song.Duration is { } duration ? (long)duration.TotalMilliseconds : null,
            })],
            RatingCount = summary.RatingCount,
            NewRatingCount = summary.NewRatingCount,
            PlayedSongCount = summary.PlayedSongCount,
            PlayCount = summary.PlayCount,
            EarlierDateAddedCount = summary.EarlierDateAddedCount,
            MayChangeDatesAdded = summary.MayChangeDatesAdded,
            Playlists = [.. summary.Playlists.Select(playlist => new LibraryImportPlaylistDto
            {
                Name = playlist.Name,
                Status = playlist.Status switch
                {
                    LibraryImportPlaylistStatus.New => LibraryImportPlaylistStatusDto.New,
                    LibraryImportPlaylistStatus.Imported => LibraryImportPlaylistStatusDto.Imported,
                    LibraryImportPlaylistStatus.Exists => LibraryImportPlaylistStatusDto.Exists,
                    LibraryImportPlaylistStatus.TooLarge => LibraryImportPlaylistStatusDto.TooLarge,
                    LibraryImportPlaylistStatus.Skipped => LibraryImportPlaylistStatusDto.Skipped,
                    _ => throw new ArgumentOutOfRangeException(nameof(summary), playlist.Status, "Unknown status."),
                },
                SongCount = playlist.SongCount,
                InLibraryCount = playlist.InLibraryCount,
                WantedCount = playlist.WantedCount,
                PlaylistId = playlist.PlaylistId,
            })],
        };
    }
}
