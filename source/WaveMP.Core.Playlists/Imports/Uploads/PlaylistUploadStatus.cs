namespace WaveMP.Core.Playlists.Imports.Uploads;

public enum PlaylistUploadStatus
{
    Ok,

    /// <summary>
    /// The profile has no upload with the id: it expired, was removed, or the server restarted.
    /// </summary>
    NotFound,

    /// <summary>
    /// The upload is a playlist of a fixed format, which has no columns to map.
    /// </summary>
    NoTable,

    /// <summary>
    /// The preset asked for does not exist, or is for another kind of table.
    /// </summary>
    PresetNotFound,
}
