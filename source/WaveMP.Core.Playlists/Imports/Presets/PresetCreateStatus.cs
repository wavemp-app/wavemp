namespace WaveMP.Core.Playlists.Imports.Presets;

public enum PresetCreateStatus
{
    Created,

    /// <summary>
    /// The name or the mapping is invalid (see <see cref="PresetCreateResult.Field"/> and
    /// <see cref="PresetCreateResult.Code"/>).
    /// </summary>
    Invalid,

    /// <summary>
    /// The profile has as many presets as it may have.
    /// </summary>
    LimitReached,

    UserNotFound,

    /// <summary>
    /// The uploaded file is gone (it expired or was removed).
    /// </summary>
    UploadNotFound,

    /// <summary>
    /// The uploaded file is no table.
    /// </summary>
    NoTable,

    /// <summary>
    /// The preset the mapping was asked to start from does not exist.
    /// </summary>
    PresetNotFound,
}
