namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// A playlist file a profile uploaded for its mapping and preview.
/// </summary>
/// <param name="Id">The id of the upload.</param>
/// <param name="UserId">The profile it belongs to.</param>
/// <param name="FileName">The name of the file, if known.</param>
/// <param name="Content">The bytes of the file.</param>
/// <param name="ExpiresAt">When it is removed unless it is used before.</param>
public sealed record PlaylistUpload(
    Guid Id,
    Guid UserId,
    string? FileName,
    byte[] Content,
    DateTimeOffset ExpiresAt);
