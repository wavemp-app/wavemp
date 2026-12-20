using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The categories whose files the clean-up removes.
/// </summary>
public sealed class LibraryCleanupRemovalRequestDto
{
    /// <summary>
    /// The categories; duplicates count once. At least one.
    /// </summary>
    [Required]
    [Length(1, 32)]
    public required IReadOnlyList<LibraryCleanupCategoryDto> Categories { get; init; }
}
