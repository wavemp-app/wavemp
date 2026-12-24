using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ImportMappingExtensions
{
    public static ImportDto ToDto(this ImportItem item)
    {
        return new ImportDto
        {
            Id = item.Id,
            Origin = item.Origin.ToDto(),
            UserId = item.UserId,
            FileName = item.FileName,
            OriginPath = item.OriginPath,
            FailedPath = item.FailedPath,
            Kind = item.Kind.ToDto(),
            SizeBytes = item.Size,
            ReceivedBytes = item.ReceivedBytes,
            Status = item.Status.ToDto(),
            Stage = item.Stage?.ToDto(),
            ErrorCode = item.ErrorCode?.ToDto(),
            TargetPath = item.TargetPath,
            TrackId = item.TrackId,
            DuplicateTrackId = item.DuplicateTrackId,
            Lookup = item.LookupStatus is { } status
                ? new ImportLookupDto
                {
                    Status = status.ToDto(),
                    Score = item.LookupScore,
                    RecordingId = item.LookupRecordingId,
                }
                : null,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            CompletedAt = item.CompletedAt,
        };
    }

    public static ImportOriginDto ToDto(this ImportOrigin origin)
    {
        return origin switch
        {
            ImportOrigin.Upload => ImportOriginDto.Upload,
            ImportOrigin.Folder => ImportOriginDto.Folder,
            ImportOrigin.Cd => ImportOriginDto.Cd,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, "Unknown origin."),
        };
    }

    public static ImportStatusDto ToDto(this ImportStatus status)
    {
        return status switch
        {
            ImportStatus.Uploading => ImportStatusDto.Uploading,
            ImportStatus.Queued => ImportStatusDto.Queued,
            ImportStatus.Processing => ImportStatusDto.Processing,
            ImportStatus.Imported => ImportStatusDto.Imported,
            ImportStatus.Rejected => ImportStatusDto.Rejected,
            ImportStatus.Failed => ImportStatusDto.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown status."),
        };
    }

    public static ImportStatus ToEntity(this ImportStatusDto status)
    {
        return status switch
        {
            ImportStatusDto.Uploading => ImportStatus.Uploading,
            ImportStatusDto.Queued => ImportStatus.Queued,
            ImportStatusDto.Processing => ImportStatus.Processing,
            ImportStatusDto.Imported => ImportStatus.Imported,
            ImportStatusDto.Rejected => ImportStatus.Rejected,
            ImportStatusDto.Failed => ImportStatus.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown status."),
        };
    }

    public static ImportStageDto ToDto(this ImportStage stage)
    {
        return stage switch
        {
            ImportStage.Checking => ImportStageDto.Checking,
            ImportStage.ReadingTags => ImportStageDto.ReadingTags,
            ImportStage.DetectingDuplicates => ImportStageDto.DetectingDuplicates,
            ImportStage.Moving => ImportStageDto.Moving,
            ImportStage.AddingToLibrary => ImportStageDto.AddingToLibrary,
            ImportStage.LookingUpMetadata => ImportStageDto.LookingUpMetadata,
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown stage."),
        };
    }

    public static ImportLookupStatusDto ToDto(this ImportLookupStatus status)
    {
        return status switch
        {
            ImportLookupStatus.Matched => ImportLookupStatusDto.Matched,
            ImportLookupStatus.NoMatch => ImportLookupStatusDto.NoMatch,
            ImportLookupStatus.Skipped => ImportLookupStatusDto.Skipped,
            ImportLookupStatus.Failed => ImportLookupStatusDto.Failed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown lookup status."),
        };
    }

    public static ImportErrorCodeDto ToDto(this ImportErrorCode code)
    {
        return code switch
        {
            ImportErrorCode.UnsupportedFormat => ImportErrorCodeDto.UnsupportedFormat,
            ImportErrorCode.Unreadable => ImportErrorCodeDto.Unreadable,
            ImportErrorCode.Protected => ImportErrorCodeDto.Protected,
            ImportErrorCode.AlreadyExists => ImportErrorCodeDto.AlreadyExists,
            ImportErrorCode.TooLarge => ImportErrorCodeDto.TooLarge,
            ImportErrorCode.Incomplete => ImportErrorCodeDto.Incomplete,
            ImportErrorCode.UploadExpired => ImportErrorCodeDto.UploadExpired,
            ImportErrorCode.NoMediaSource => ImportErrorCodeDto.NoMediaSource,
            ImportErrorCode.MediaSourceNotWritable => ImportErrorCodeDto.MediaSourceNotWritable,
            ImportErrorCode.InvalidTarget => ImportErrorCodeDto.InvalidTarget,
            ImportErrorCode.FileMissing => ImportErrorCodeDto.FileMissing,
            ImportErrorCode.Duplicate => ImportErrorCodeDto.Duplicate,
            ImportErrorCode.Unexpected => ImportErrorCodeDto.Unexpected,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown import error."),
        };
    }
}
