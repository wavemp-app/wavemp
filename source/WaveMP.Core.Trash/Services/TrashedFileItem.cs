using WaveMP.Data.Entities;

namespace WaveMP.Core.Trash.Services;

/// <summary>
/// A file in the trash as the admin sees it.
/// </summary>
/// <param name="File">The entry of the file.</param>
/// <param name="SourceName">Name of its media source, or <c>null</c> if the source no longer exists.</param>
/// <param name="ExpiresAt">When the clean-up of the trash deletes the file for good, by the current settings.</param>
public sealed record TrashedFileItem(TrashedFile File, string? SourceName, DateTimeOffset ExpiresAt);
