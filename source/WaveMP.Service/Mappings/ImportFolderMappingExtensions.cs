using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ImportFolderMappingExtensions
{
    public static ImportFolderStatusDto ToDto(this ImportFolderStatus status)
    {
        return new ImportFolderStatusDto
        {
            Path = status.Path,
            State = status.State.ToDto(),
            FileEvents = status.FileEvents,
            WaitingCount = status.WaitingCount,
            FailedCount = status.FailedCount,
            LastCheckedAt = status.LastCheckedAt,
        };
    }

    public static ImportFolderStateDto ToDto(this ImportFolderState state)
    {
        return state switch
        {
            ImportFolderState.Disabled => ImportFolderStateDto.Disabled,
            ImportFolderState.Missing => ImportFolderStateDto.Missing,
            ImportFolderState.NotWritable => ImportFolderStateDto.NotWritable,
            ImportFolderState.Watching => ImportFolderStateDto.Watching,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown state."),
        };
    }

    public static ImportFolderSettingsDto ToDto(this ImportFolderSettings settings)
    {
        return new ImportFolderSettingsDto
        {
            Enabled = settings.Enabled,
            PollingIntervalSeconds = settings.PollingIntervalSeconds,
            DuplicateHandling = settings.DuplicateHandling.ToDto(),
        };
    }

    public static ImportDuplicateHandlingDto ToDto(this ImportDuplicateHandling handling)
    {
        return handling switch
        {
            ImportDuplicateHandling.Review => ImportDuplicateHandlingDto.Review,
            ImportDuplicateHandling.Skip => ImportDuplicateHandlingDto.Skip,
            _ => throw new ArgumentOutOfRangeException(nameof(handling), handling, "Unknown handling."),
        };
    }

    public static ImportDuplicateHandling ToEntity(this ImportDuplicateHandlingDto handling)
    {
        return handling switch
        {
            ImportDuplicateHandlingDto.Review => ImportDuplicateHandling.Review,
            ImportDuplicateHandlingDto.Skip => ImportDuplicateHandling.Skip,
            _ => throw new ArgumentOutOfRangeException(nameof(handling), handling, "Unknown handling."),
        };
    }

    public static UpdateImportFolderSettingsCommand ToCommand(this UpdateImportFolderSettingsDto request)
    {
        return new UpdateImportFolderSettingsCommand(
            request.Enabled,
            request.PollingIntervalSeconds,
            request.DuplicateHandling?.ToEntity());
    }

    /// <summary>
    /// The JSON name of the field in <see cref="UpdateImportFolderSettingsDto"/>, the key of its validation errors.
    /// </summary>
    public static string ToJsonName(this ImportFolderSettingsField field)
    {
        return field switch
        {
            ImportFolderSettingsField.PollingIntervalSeconds => "pollingIntervalSeconds",
            ImportFolderSettingsField.DuplicateHandling => "duplicateHandling",
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }
}
