namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// The result of an upload of a playlist file.
/// </summary>
/// <param name="Status">Whether the file was read and kept.</param>
/// <param name="Upload">The kept file, if <see cref="PlaylistFileStatus.Ok"/>.</param>
/// <param name="Format">Its format.</param>
/// <param name="Mapping">The proposed mapping of a table; <c>null</c> for a fixed format, which goes straight to the
/// preview.</param>
public sealed record PlaylistUploadResult(
    PlaylistFileStatus Status,
    PlaylistUpload? Upload = null,
    PlaylistFileFormat? Format = null,
    PlaylistMappingView? Mapping = null);
