using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ProtectedFileMappingExtensions
{
    public static ProtectedFileDto ToDto(this ProtectedFileRow row)
    {
        return new ProtectedFileDto
        {
            Id = row.MediaFileId,
            SourceId = row.SourceId,
            SourceName = row.SourceName,
            RelativePath = row.RelativePath,
            DirectoryPath = row.DirectoryPath,
            FileName = row.FileName,
            Kind = row.Kind.ToDto(),
            SizeBytes = row.Size,
            FirstSeenAt = row.FirstSeenAt,
            Title = row.Title,
            Artist = row.Artist,
            TrackId = row.TrackId,
            TrackTitle = row.TrackTitle,
        };
    }
}
