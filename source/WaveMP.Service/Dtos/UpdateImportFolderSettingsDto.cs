using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the settings of the import folder. Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateImportFolderSettingsDto
{
    /// <summary>
    /// Whether new files of the import folder are imported.
    /// </summary>
    public bool? Enabled { get; init; }

    /// <summary>
    /// Seconds between two looks into the import folder.
    /// </summary>
    [Range(10, 3600)]
    public int? PollingIntervalSeconds { get; init; }

    /// <summary>
    /// What happens to a file whose song is already in the library.
    /// </summary>
    public ImportDuplicateHandlingDto? DuplicateHandling { get; init; }
}
