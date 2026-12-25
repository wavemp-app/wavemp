using WaveMP.Core.Scanning.Sources;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class MediaSourceMappingExtensions
{
    /// <summary>
    /// The source as the API returns it; the path only if <paramref name="withPath"/> (for admins).
    /// </summary>
    public static MediaSourceDto ToDto(this MediaSourceOverview source, bool withPath = true)
    {
        return new MediaSourceDto
        {
            Id = source.Id,
            Name = source.Name,
            Path = withPath ? source.Path : null,
            FollowsMediaPath = source.FollowsMediaPath,
            IsActive = source.IsActive,
            IsAvailable = source.IsAvailable,
            IsWatched = source.IsWatched,
            TrackCount = source.TrackCount,
            FileCount = source.FileCount,
            CreatedAt = source.CreatedAt,
            UpdatedAt = source.UpdatedAt,
        };
    }
}
