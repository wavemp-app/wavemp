using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// What a split does: the files of the song with the new path of each file that becomes the new song.
/// </summary>
/// <param name="Song">The song that is split; it keeps its id and the data of the profiles.</param>
/// <param name="BaseName">The base name of the new song.</param>
/// <param name="ProposedBaseName">The base name WaveMP proposes for the chosen files.</param>
/// <param name="Files">All files of the song with what happens to each.</param>
/// <param name="NewTrackId">The id of the new song, once it was made.</param>
public sealed record TrackSplitPreview(
    TrackMergeSong Song,
    string BaseName,
    string ProposedBaseName,
    IReadOnlyList<TrackSplitPlannedFile> Files,
    Guid? NewTrackId = null);

/// <summary>
/// A file of a song that is split.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Moves">Whether it becomes a file of the new song.</param>
/// <param name="NewRelativePath">Its path after the split relative to the folder of the source.</param>
public sealed record TrackSplitPlannedFile(TrackMergeFile File, bool Moves, string NewRelativePath);
