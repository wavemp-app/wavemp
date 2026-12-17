namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Changes the settings of the import folder. Every <c>null</c> value keeps the current value.
/// </summary>
public sealed record UpdateImportFolderSettingsCommand(
    bool? Enabled = null,
    int? PollingIntervalSeconds = null,
    ImportDuplicateHandling? DuplicateHandling = null);
