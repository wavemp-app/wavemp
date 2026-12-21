using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Kind of a problem of the library found by the library check. Clients translate it.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryIssueTypeDto>))]
public enum LibraryIssueTypeDto
{
    /// <summary>
    /// A file cannot be read completely: it is damaged, ffprobe cannot read it or its tags cannot be read (see
    /// fileIssue).
    /// </summary>
    UnreadableFile,

    /// <summary>
    /// Automatic organizing could not move the files of the track to the place of the layout template (see
    /// organizeConflict), e.g. because another file has the new name already; the track stays where it is until the
    /// admin moves it on the organize page. Not found by the check but recorded when the move was tried; gone once
    /// the files of the track moved.
    /// </summary>
    OrganizeConflict,

    /// <summary>
    /// The tags of the file of the track lack the title, the artist or the album (see missingTags).
    /// </summary>
    MissingTags,

    /// <summary>
    /// The track has no album, so clients show it under their text for an unknown album.
    /// </summary>
    UnknownAlbum,

    /// <summary>
    /// The track has no cover: neither its own nor one of its album, also no online cover.
    /// </summary>
    MissingCover,

    /// <summary>
    /// Another track has the same artist and title and a similar duration (see relatedTrack).
    /// </summary>
    PossibleDuplicate,

    /// <summary>
    /// The track has a video but no audio file. A hint only.
    /// </summary>
    VideoWithoutAudio,

    /// <summary>
    /// The track has an audio file but no video. A hint only.
    /// </summary>
    AudioWithoutVideo,

    /// <summary>
    /// An artist name of the track may name several artists (a comma, a slash, or "&amp;", "and", "x" or "+" between
    /// spaces) and the tags do not hold the artists as separate values; see suggestedArtists. A hint only.
    /// </summary>
    PossibleMultipleArtists,
}
