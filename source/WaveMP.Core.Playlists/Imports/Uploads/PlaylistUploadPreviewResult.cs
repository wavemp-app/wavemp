namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// The result of the preview of an upload: its playlists with what an import would do with their songs.
/// </summary>
/// <param name="Status">Whether the upload and its preset were found.</param>
/// <param name="Preview">The preview, if <see cref="PlaylistUploadStatus.Ok"/>; its own status tells whether the
/// file gave songs.</param>
public sealed record PlaylistUploadPreviewResult(PlaylistUploadStatus Status, PlaylistImportPreview? Preview = null);
