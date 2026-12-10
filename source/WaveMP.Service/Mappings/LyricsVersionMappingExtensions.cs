using WaveMP.Core.Lyrics.Versions;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class LyricsVersionMappingExtensions
{
    public static LyricsVersionDto ToDto(this LyricsVersion version)
    {
        return new LyricsVersionDto
        {
            Id = version.Id,
            FileName = version.FileName,
            Origin = version.Origin.ToDto(),
            ReplacedAt = version.ReplacedAt,
            Size = version.Size,
            IsCurrent = version.IsCurrent,
            Type = version.Type.ToDto(),
            LineCount = version.LineCount,
            Preview = version.Preview,
        };
    }

    public static LyricsVersionOriginDto ToDto(this ReplacedLyricsOrigin origin)
    {
        return origin switch
        {
            ReplacedLyricsOrigin.File => LyricsVersionOriginDto.File,
            ReplacedLyricsOrigin.Database => LyricsVersionOriginDto.Database,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, "Unknown origin of replaced lyrics."),
        };
    }

    /// <summary>
    /// One page of the earlier lyrics files of a song; there are few, so they are paged in memory.
    /// </summary>
    public static PageDto<LyricsVersionDto> ToPageDto(
        this IReadOnlyList<LyricsVersion> versions,
        int offset,
        int limit)
    {
        return new PageDto<LyricsVersionDto>
        {
            Items = [.. versions.Skip(offset).Take(limit).Select(version => version.ToDto())],
            Offset = offset,
            Limit = limit,
            Total = versions.Count,
        };
    }
}
