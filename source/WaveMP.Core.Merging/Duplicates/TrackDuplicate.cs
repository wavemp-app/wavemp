using WaveMP.Core.Merging.Merges;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Duplicates;

/// <summary>
/// A possible duplicate of a song, with the kind of merge it would be.
/// </summary>
/// <param name="Song">The other song.</param>
/// <param name="Kind">Whether the two songs together bring audio and video or duplicates of the same kind.</param>
public sealed record TrackDuplicate(TrackDuplicateRow Song, TrackMergeKind Kind);
