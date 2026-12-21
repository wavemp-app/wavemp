namespace WaveMP.Service.Dtos;

/// <summary>
/// A song waiting in the queue of automatic organizing, with where it lies now and why it waits.
/// </summary>
public sealed class AutoOrganizeQueueEntryDto
{
    public required Guid TrackId { get; init; }

    public required string Title { get; init; }

    /// <summary>
    /// The main artist of the song, if it has one.
    /// </summary>
    public ArtistReferenceDto? Artist { get; init; }

    public required Guid SourceId { get; init; }

    public required string SourceName { get; init; }

    /// <summary>
    /// Folder of the files of the song, relative to the media folder; empty for the media folder itself.
    /// </summary>
    public required string DirectoryPath { get; init; }

    /// <summary>
    /// Base name of the files of the song.
    /// </summary>
    public required string BaseName { get; init; }

    /// <summary>
    /// The last change that queued the song.
    /// </summary>
    public required AutoOrganizeTriggerDto Trigger { get; init; }

    /// <summary>
    /// Why the song waits right now.
    /// </summary>
    public required AutoOrganizeWaitDto Wait { get; init; }

    /// <summary>
    /// When the song was queued first.
    /// </summary>
    public required DateTimeOffset QueuedAt { get; init; }

    /// <summary>
    /// When the song was queued last.
    /// </summary>
    public required DateTimeOffset ChangedAt { get; init; }

    /// <summary>
    /// When the delay after its last change is over; the song is not moved before.
    /// </summary>
    public required DateTimeOffset DueAt { get; init; }

    /// <summary>
    /// When the song was last tried; null before the first attempt.
    /// </summary>
    public DateTimeOffset? CheckedAt { get; init; }
}
