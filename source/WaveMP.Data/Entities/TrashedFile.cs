namespace WaveMP.Data.Entities;

/// <summary>
/// A file of the media folder that WaveMP moved into the trash instead of deleting it. The file lies in the trash
/// folder of its media source (<c>.wavemp-trash</c> in the folder of the source) below a folder of the move, which is
/// named by the time of the move, under its original relative path, e.g.
/// <c>.wavemp-trash/20261216T101500Z-3f2a9c1b/Band/Album/cover.png</c>. It stays there until it is restored, deleted
/// for good by an admin or its time in the trash runs out. The source is kept as its id without a foreign key, so the
/// entry outlives a removed source; a later clean-up drops entries of sources that no longer exist.
/// </summary>
public class TrashedFile
{
    public Guid Id { get; set; }

    /// <summary>
    /// The media source the file belongs to.
    /// </summary>
    public required Guid SourceId { get; set; }

    /// <summary>
    /// Where the file was, relative to the folder of the source and separated by <c>/</c>, e.g.
    /// <c>Band/Album/cover.png</c>. Restoring puts it back there.
    /// </summary>
    public required string OriginalPath { get; set; }

    /// <summary>
    /// Where the file is now, relative to the trash folder of the source and separated by <c>/</c>, e.g.
    /// <c>20261216T101500Z-3f2a9c1b/Band/Album/cover.png</c>.
    /// </summary>
    public required string TrashPath { get; set; }

    /// <summary>
    /// Size of the file in bytes.
    /// </summary>
    public required long Size { get; set; }

    public required TrashReason Reason { get; set; }

    /// <summary>
    /// When the file was moved into the trash; its time in the trash counts from here.
    /// </summary>
    public required DateTimeOffset TrashedAt { get; set; }
}
