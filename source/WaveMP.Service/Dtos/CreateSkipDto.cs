using WaveMP.Service.Validators;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Records that the current profile skipped a song.
/// </summary>
public sealed class CreateSkipDto
{
    /// <summary>
    /// Id of the song the profile skipped.
    /// </summary>
    [RequiredValue]
    public required Guid TrackId { get; init; }

    /// <summary>
    /// When the profile skipped it; now if missing. Like the start of a play, it must not lie in the future or be
    /// older than seven days.
    /// </summary>
    public DateTimeOffset? SkippedAt { get; init; }
}
