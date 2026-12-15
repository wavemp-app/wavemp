using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The fields that change in every track of a selection, like UpdateTrackMetadata. Missing members stay as they are
/// in every track; null or an empty text removes the value from the tags. The title and the number of a track are not
/// part of it: the title is never changed for several tracks, and the tracks are numbered with
/// numberInSelectionOrder.
/// </summary>
/// <remarks>
/// Whether a member is present is recorded when it is set: the JSON serializer only sets the members of the request,
/// also when they are null.
/// </remarks>
public sealed class TrackMetadataBatchChangesDto
{
    /// <summary>
    /// New artists in their order, each with its role; replaces all artists of each file. An empty list removes the
    /// artists.
    /// </summary>
    [MaxLength(LibraryLimits.MaxArtists)]
    public IReadOnlyList<ArtistCreditInputDto>? Artists
    {
        get;
        init
        {
            field = value;
            HasArtists = true;
        }
    }

    /// <summary>
    /// New album.
    /// </summary>
    [StringLength(LibraryLimits.NameMaxLength)]
    public string? Album
    {
        get;
        init
        {
            field = value;
            HasAlbum = true;
        }
    }

    /// <summary>
    /// New album artists in their order; replaces all album artists of each file. An empty list removes the album
    /// artists.
    /// </summary>
    [MaxLength(LibraryLimits.MaxArtists)]
    public IReadOnlyList<AlbumArtistInputDto>? AlbumArtists
    {
        get;
        init
        {
            field = value;
            HasAlbumArtists = true;
        }
    }

    /// <summary>
    /// New year.
    /// </summary>
    [Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)]
    public int? Year
    {
        get;
        init
        {
            field = value;
            HasYear = true;
        }
    }

    /// <summary>
    /// New number of the disc; the number of discs in each file stays.
    /// </summary>
    [Range(1, LibraryLimits.MaxNumber)]
    public int? DiscNumber
    {
        get;
        init
        {
            field = value;
            HasDiscNumber = true;
        }
    }

    /// <summary>
    /// New genre; replaces all genres of each file.
    /// </summary>
    [StringLength(LibraryLimits.GenreMaxLength)]
    public string? Genre
    {
        get;
        init
        {
            field = value;
            HasGenre = true;
        }
    }

    /// <summary>
    /// New mood; replaces all moods of each file.
    /// </summary>
    [StringLength(LibraryLimits.MoodMaxLength)]
    public string? Mood
    {
        get;
        init
        {
            field = value;
            HasMood = true;
        }
    }

    [JsonIgnore]
    public bool HasArtists { get; private set; }

    [JsonIgnore]
    public bool HasAlbum { get; private set; }

    [JsonIgnore]
    public bool HasAlbumArtists { get; private set; }

    [JsonIgnore]
    public bool HasYear { get; private set; }

    [JsonIgnore]
    public bool HasDiscNumber { get; private set; }

    [JsonIgnore]
    public bool HasGenre { get; private set; }

    [JsonIgnore]
    public bool HasMood { get; private set; }
}
