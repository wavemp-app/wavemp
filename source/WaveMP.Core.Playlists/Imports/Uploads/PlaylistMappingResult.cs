namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// The result of reading the table of an upload with a mapping.
/// </summary>
public sealed record PlaylistMappingResult(PlaylistUploadStatus Status, PlaylistMappingView? View = null);
