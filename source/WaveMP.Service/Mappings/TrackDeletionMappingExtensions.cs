using WaveMP.Core.Trash.Deletions;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class TrackDeletionMappingExtensions
{
    public static TrackDeletionDto ToDto(this TrackDeletionPreview preview)
    {
        return new TrackDeletionDto
        {
            TrackId = preview.TrackId,
            DeletesSong = preview.DeletesSong,
            Files = [.. preview.Files.Select(file => new TrackDeletionFileDto
            {
                Id = file.Id,
                RelativePath = file.RelativePath,
                Kind = file.Kind.ToDto(),
                SizeBytes = file.Size,
            })],
            TotalSizeBytes = preview.TotalSize,
            RemainingFileCount = preview.RemainingFiles,
            PlayCount = preview.Plays,
            RatingCount = preview.Ratings,
            PlaylistEntryCount = preview.PlaylistEntries,
            FavoriteCount = preview.Favorites,
        };
    }
}
