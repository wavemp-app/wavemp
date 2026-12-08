namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The result of reading a playlist file.
/// </summary>
/// <param name="Status">Whether the file was read.</param>
/// <param name="File">The playlists of the file, if <see cref="PlaylistFileStatus.Ok"/>.</param>
public sealed record PlaylistFileResult(PlaylistFileStatus Status, PlaylistFile? File = null)
{
    public static PlaylistFileResult Of(PlaylistFileStatus status)
    {
        return new PlaylistFileResult(status);
    }
}
