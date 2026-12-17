using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Starts an upload of a file in parts.
/// </summary>
public sealed class CreateImportUploadDto
{
    /// <summary>
    /// The name of the file with its extension, e.g. "01 Song.flac"; a path is cut to its last part.
    /// </summary>
    [Required]
    [StringLength(1024, MinimumLength = 1)]
    public required string FileName { get; init; }

    /// <summary>
    /// The size of the whole file in bytes.
    /// </summary>
    [Required]
    [Range(1, long.MaxValue)]
    public required long SizeBytes { get; init; }
}
