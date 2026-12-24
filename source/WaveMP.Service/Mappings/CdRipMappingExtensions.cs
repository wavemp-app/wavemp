using WaveMP.Core.CdRips.Discs;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class CdRipMappingExtensions
{
    public static CdRipDto ToDto(this CdRip rip)
    {
        return new CdRipDto
        {
            Id = rip.Id,
            UserId = rip.UserId,
            DiscId = rip.DiscId,
            Status = rip.Status.ToDto(),
            Stage = rip.Stage?.ToDto(),
            ErrorCode = rip.ErrorCode?.ToDto(),
            Lookup = rip is { LookupStatus: { } status, MetadataSource: { } source }
                ? new CdRipLookupDto { Status = status.ToDto(), Source = source.ToDto(), ReleaseId = rip.ReleaseId }
                : null,
            AlbumTitle = rip.AlbumTitle,
            AlbumArtist = rip.AlbumArtist,
            AlbumId = rip.AlbumId,
            CoverStatus = rip.CoverStatus?.ToDto(),
            Tracks = [.. rip.Tracks.Select(track => track.ToDto())],
            CreatedAt = rip.CreatedAt,
            UpdatedAt = rip.UpdatedAt,
            CompletedAt = rip.CompletedAt,
        };
    }

    public static CdRipTrackDto ToDto(this CdRipTrack track)
    {
        return new CdRipTrackDto
        {
            Number = track.Number,
            Sectors = track.Sectors,
            DurationMs = track.Sectors * 1000L / DiscToc.SectorsPerSecond,
            Uploaded = track.WavBytes is not null,
            WavBytes = track.WavBytes,
            CdTextTitle = track.CdTextTitle,
            CdTextPerformer = track.CdTextPerformer,
            Title = track.Title,
            Artist = track.Artist,
            ImportId = track.ImportId,
        };
    }

    public static CdRipStatusDto ToDto(this CdRipStatus status)
    {
        return status switch
        {
            CdRipStatus.Uploading => CdRipStatusDto.Uploading,
            CdRipStatus.Queued => CdRipStatusDto.Queued,
            CdRipStatus.Processing => CdRipStatusDto.Processing,
            CdRipStatus.Importing => CdRipStatusDto.Importing,
            CdRipStatus.Completed => CdRipStatusDto.Completed,
            CdRipStatus.Failed => CdRipStatusDto.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown status."),
        };
    }

    public static CdRipStageDto ToDto(this CdRipStage stage)
    {
        return stage switch
        {
            CdRipStage.LookingUp => CdRipStageDto.LookingUp,
            CdRipStage.Encoding => CdRipStageDto.Encoding,
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown stage."),
        };
    }

    public static CdRipErrorCodeDto ToDto(this CdRipErrorCode code)
    {
        return code switch
        {
            CdRipErrorCode.UploadExpired => CdRipErrorCodeDto.UploadExpired,
            CdRipErrorCode.TrackMissing => CdRipErrorCodeDto.TrackMissing,
            CdRipErrorCode.EncodingFailed => CdRipErrorCodeDto.EncodingFailed,
            CdRipErrorCode.Unexpected => CdRipErrorCodeDto.Unexpected,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown error code."),
        };
    }

    public static CdRipLookupStatusDto ToDto(this CdRipLookupStatus status)
    {
        return status switch
        {
            CdRipLookupStatus.Matched => CdRipLookupStatusDto.Matched,
            CdRipLookupStatus.NoMatch => CdRipLookupStatusDto.NoMatch,
            CdRipLookupStatus.Skipped => CdRipLookupStatusDto.Skipped,
            CdRipLookupStatus.Failed => CdRipLookupStatusDto.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown lookup status."),
        };
    }

    public static CdRipMetadataSourceDto ToDto(this CdRipMetadataSource source)
    {
        return source switch
        {
            CdRipMetadataSource.MusicBrainz => CdRipMetadataSourceDto.MusicBrainz,
            CdRipMetadataSource.CdText => CdRipMetadataSourceDto.CdText,
            CdRipMetadataSource.None => CdRipMetadataSourceDto.None,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown source."),
        };
    }

    public static CdRipCoverStatusDto ToDto(this CdRipCoverStatus status)
    {
        return status switch
        {
            CdRipCoverStatus.Saved => CdRipCoverStatusDto.Saved,
            CdRipCoverStatus.AlbumHasCover => CdRipCoverStatusDto.AlbumHasCover,
            CdRipCoverStatus.NotFound => CdRipCoverStatusDto.NotFound,
            CdRipCoverStatus.Skipped => CdRipCoverStatusDto.Skipped,
            CdRipCoverStatus.Failed => CdRipCoverStatusDto.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown cover status."),
        };
    }
}
