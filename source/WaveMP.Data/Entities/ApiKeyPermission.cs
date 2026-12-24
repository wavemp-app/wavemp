namespace WaveMP.Data.Entities;

/// <summary>
/// What a personal API key allows, one or more per key. A key never allows more than its profile may do: the profile
/// grants only permissions it has itself, and a permission the profile loses later no longer applies. Stored as its
/// name.
/// </summary>
public enum ApiKeyPermission
{
    /// <summary>
    /// Read the library and the own data of the profile: songs, albums, artists, playlists, favorites, statistics and
    /// the media of the songs.
    /// </summary>
    ReadLibrary,

    /// <summary>
    /// Control the playback: the devices of the profile and their real-time connection, the saved playback state,
    /// the songs of the radio and of autoplay, and the plays and skips the profile reports.
    /// </summary>
    ControlPlayback,

    /// <summary>
    /// Change the own collection and settings of the profile: favorites, ratings, playlists, own albums and settings.
    /// </summary>
    ManageCollection,

    /// <summary>
    /// Import audio and video files into the library (upload); only for profiles that may import files.
    /// </summary>
    Upload,

    /// <summary>
    /// Everything the administration offers; only for admin profiles.
    /// </summary>
    Admin,
}
