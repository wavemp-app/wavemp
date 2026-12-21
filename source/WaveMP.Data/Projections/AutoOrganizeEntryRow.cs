using WaveMP.Data.Entities;

namespace WaveMP.Data.Projections;

/// <summary>
/// A song of the queue of automatic organizing with where it lies now.
/// </summary>
/// <param name="TrackId">Id of the song.</param>
/// <param name="Title">Its title.</param>
/// <param name="ArtistId">Id of its artist, if it has one.</param>
/// <param name="ArtistName">Name of its artist, if it has one.</param>
/// <param name="SourceId">Its media source.</param>
/// <param name="SourceName">Name of its media source.</param>
/// <param name="DirectoryPath">Its folder, relative to the media folder.</param>
/// <param name="BaseName">Base name of its files.</param>
/// <param name="Trigger">The last change that queued it.</param>
/// <param name="QueuedAt">When it was queued first.</param>
/// <param name="ChangedAt">When it was queued last.</param>
/// <param name="DueAt">When the delay after its last change is over.</param>
/// <param name="WaitReason">Why the last attempt did not move it.</param>
/// <param name="CheckedAt">When it was last tried.</param>
public sealed record AutoOrganizeEntryRow(
    Guid TrackId,
    string Title,
    Guid? ArtistId,
    string? ArtistName,
    Guid SourceId,
    string SourceName,
    string DirectoryPath,
    string BaseName,
    AutoOrganizeTrigger Trigger,
    DateTimeOffset QueuedAt,
    DateTimeOffset ChangedAt,
    DateTimeOffset DueAt,
    AutoOrganizeWaitReason? WaitReason,
    DateTimeOffset? CheckedAt);
