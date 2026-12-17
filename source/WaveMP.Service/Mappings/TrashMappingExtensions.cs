using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;
using WaveMP.Core.Trash.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class TrashMappingExtensions
{
    public static TrashedFileDto ToDto(this TrashedFileItem item)
    {
        string path = item.File.OriginalPath;
        int separator = path.LastIndexOf('/');
        return new TrashedFileDto
        {
            Id = item.File.Id,
            SourceId = item.File.SourceId,
            SourceName = item.SourceName,
            OriginalPath = path,
            FileName = separator < 0 ? path : path[(separator + 1)..],
            DirectoryPath = separator < 0 ? string.Empty : path[..separator],
            SizeBytes = item.File.Size,
            Reason = item.File.Reason.ToDto(),
            TrashedAt = item.File.TrashedAt,
            ExpiresAt = item.ExpiresAt,
        };
    }

    public static TrashReasonDto ToDto(this TrashReason reason)
    {
        return reason switch
        {
            TrashReason.Deleted => TrashReasonDto.Deleted,
            TrashReason.Merged => TrashReasonDto.Merged,
            TrashReason.CleanedUp => TrashReasonDto.CleanedUp,
            TrashReason.Replaced => TrashReasonDto.Replaced,
            TrashReason.Unknown => TrashReasonDto.Unknown,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown trash reason."),
        };
    }

    public static TrashedFileSortField ToEntity(this TrashedFileSortDto sort)
    {
        return sort switch
        {
            TrashedFileSortDto.TrashedAt => TrashedFileSortField.TrashedAt,
            TrashedFileSortDto.Path => TrashedFileSortField.Path,
            TrashedFileSortDto.Size => TrashedFileSortField.Size,
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, "Unknown sort key."),
        };
    }

    public static TrashSummaryDto ToDto(this TrashSummary summary)
    {
        return new TrashSummaryDto
        {
            Count = summary.Count,
            TotalSizeBytes = summary.TotalSize,
            RetentionDays = summary.RetentionDays,
        };
    }

    public static TrashEmptyResultDto ToDto(this TrashEmptyResult result)
    {
        return new TrashEmptyResultDto { DeletedCount = result.DeletedCount, FailedCount = result.FailedCount };
    }

    public static TrashSettingsDto ToDto(this TrashSettings settings)
    {
        return new TrashSettingsDto { RetentionDays = settings.RetentionDays };
    }

    public static UpdateTrashSettingsCommand ToCommand(this UpdateTrashSettingsDto request)
    {
        return new UpdateTrashSettingsCommand(request.RetentionDays);
    }

    /// <summary>
    /// The JSON name of the field in <see cref="UpdateTrashSettingsDto"/>, the key of its validation errors.
    /// </summary>
    public static string ToJsonName(this TrashSettingsField field)
    {
        return field switch
        {
            TrashSettingsField.RetentionDays => "retentionDays",
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }
}
