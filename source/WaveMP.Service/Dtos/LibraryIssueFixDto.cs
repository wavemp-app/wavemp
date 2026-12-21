using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A way to fix a problem of the library that clients offer next to it; the server decides which apply.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryIssueFixDto>))]
public enum LibraryIssueFixDto
{
    /// <summary>
    /// Edit the tags of the track in the metadata editor (UpdateTrackMetadata).
    /// </summary>
    EditMetadata,

    /// <summary>
    /// Search the tags and the cover of the track online (SearchTrackOnlineMatches).
    /// </summary>
    SearchOnline,

    /// <summary>
    /// Answer whether the artist name stands for several artists: write SuggestedArtists or keep the current artists
    /// (UpdateTrackMetadata).
    /// </summary>
    SplitArtists,

    /// <summary>
    /// Choose the files of the track (GetTrackFileSelection).
    /// </summary>
    ShowFiles,

    /// <summary>
    /// Move the files of the track on the organize page, after a preview (CreateOrganizePreview).
    /// </summary>
    OpenOrganize,
}
