namespace WaveMP.Core.Users.Permissions;

/// <summary>
/// Something a profile may do beyond listening, e.g. an entry of the context menu of a song that only some profiles
/// see. Clients show such actions only if the session of the profile names the permission.
/// </summary>
public enum ProfilePermission
{
    /// <summary>
    /// Edit the metadata of a song, including where the song lies in its files (video start and end).
    /// </summary>
    EditMetadata,

    /// <summary>
    /// See the files of a song and choose which of them it plays.
    /// </summary>
    ManageFiles,

    /// <summary>
    /// Gather songs into own albums and take them out again.
    /// </summary>
    ManageOwnAlbums,

    /// <summary>
    /// Import audio and video files into the library (upload). Admins always may; the admin can allow it to other
    /// profiles (see <see cref="Data.Entities.User.CanImportFiles"/>).
    /// </summary>
    ImportFiles,

    /// <summary>
    /// Delete songs or single files of them; the files go into the trash.
    /// </summary>
    DeleteSongs,

    /// <summary>
    /// Merge songs that are the same (an audio file and a video with different names, or duplicates) and split a song
    /// whose files do not belong together.
    /// </summary>
    MergeSongs,
}
