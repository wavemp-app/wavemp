using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Something the profile of a session may do beyond listening. Clients offer the matching actions (e.g. in the
/// context menu of a song) only if the session names the permission.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PermissionDto>))]
public enum PermissionDto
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
    /// Import audio and video files into the library (upload, <c>/api/v1/imports</c>). Admins always may; the admin
    /// can allow it to other profiles.
    /// </summary>
    ImportFiles,

    /// <summary>
    /// Delete songs or single files of them (DeleteTrack, DeleteTrackFiles); the files go into the trash.
    /// </summary>
    DeleteSongs,

    /// <summary>
    /// Merge songs and split a song (MergeTracks, SplitTrack), see the duplicate suggestions of the review area
    /// (ListTrackDuplicates).
    /// </summary>
    MergeSongs,
}
