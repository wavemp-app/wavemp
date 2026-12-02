using WaveMP.Core.Images.Versions;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class PictureVersionMappingExtensions
{
    public static PictureVersionDto ToDto(this PictureVersion version)
    {
        return new PictureVersionDto
        {
            Id = version.Id,
            FileName = version.FileName,
            ReplacedAt = version.ReplacedAt,
            Size = version.Size,
            IsCurrent = version.IsCurrent,
        };
    }

    /// <summary>
    /// One page of the earlier pictures of an owner; there are few, so they are paged in memory.
    /// </summary>
    public static PageDto<PictureVersionDto> ToPageDto(
        this IReadOnlyList<PictureVersion> versions,
        int offset,
        int limit)
    {
        return new PageDto<PictureVersionDto>
        {
            Items = [.. versions.Skip(offset).Take(limit).Select(version => version.ToDto())],
            Offset = offset,
            Limit = limit,
            Total = versions.Count,
        };
    }
}
