using System.Text.Json.Serialization;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The answer of the disc ID lookup of the MusicBrainz API
/// (<c>/ws/2/discid/{discid}?inc=artist-credits+recordings</c>): the releases that have the disc, with their media and
/// tracks. An answer of the fuzzy lookup by the table of contents has the same list of releases.
/// </summary>
public sealed class MusicBrainzDiscLookup
{
    [JsonPropertyName("releases")]
    public IReadOnlyList<MusicBrainzDiscRelease> Releases { get; init; } = [];
}

/// <summary>
/// A release of the disc ID lookup, with all its media and their tracks.
/// </summary>
public sealed class MusicBrainzDiscRelease
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>
    /// Status such as <c>Official</c> or <c>Bootleg</c>.
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>
    /// Date of the release: <c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>.
    /// </summary>
    [JsonPropertyName("date")]
    public string? Date { get; init; }

    [JsonPropertyName("artist-credit")]
    public IReadOnlyList<MusicBrainzCredit> ArtistCredit { get; init; } = [];

    /// <summary>
    /// Which pictures the Cover Art Archive has for the release; <c>null</c> if the answer does not tell.
    /// </summary>
    [JsonPropertyName("cover-art-archive")]
    public MusicBrainzCoverArtInfo? CoverArtArchive { get; init; }

    [JsonPropertyName("media")]
    public IReadOnlyList<MusicBrainzDiscMedium> Media { get; init; } = [];
}

/// <summary>
/// The pictures of a release in the Cover Art Archive.
/// </summary>
public sealed class MusicBrainzCoverArtInfo
{
    /// <summary>
    /// Whether the release has a front cover.
    /// </summary>
    [JsonPropertyName("front")]
    public bool Front { get; init; }
}

/// <summary>
/// A medium of a release of the disc ID lookup: its discs and its tracks.
/// </summary>
public sealed class MusicBrainzDiscMedium
{
    /// <summary>
    /// Number of the medium in the release (the disc number).
    /// </summary>
    [JsonPropertyName("position")]
    public int? Position { get; init; }

    /// <summary>
    /// Format such as <c>CD</c>.
    /// </summary>
    [JsonPropertyName("format")]
    public string? Format { get; init; }

    [JsonPropertyName("track-count")]
    public int? TrackCount { get; init; }

    /// <summary>
    /// The disc IDs of the medium.
    /// </summary>
    [JsonPropertyName("discs")]
    public IReadOnlyList<MusicBrainzDisc> Discs { get; init; } = [];

    [JsonPropertyName("tracks")]
    public IReadOnlyList<MusicBrainzDiscTrack> Tracks { get; init; } = [];
}

/// <summary>
/// A disc ID of a medium.
/// </summary>
public sealed class MusicBrainzDisc
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }
}

/// <summary>
/// A track of a medium with its recording.
/// </summary>
public sealed class MusicBrainzDiscTrack
{
    /// <summary>
    /// The id of the track on the release.
    /// </summary>
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    /// <summary>
    /// The position of the track on its medium, from 1.
    /// </summary>
    [JsonPropertyName("position")]
    public int? Position { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>
    /// The artists of the track; often the same as those of the recording.
    /// </summary>
    [JsonPropertyName("artist-credit")]
    public IReadOnlyList<MusicBrainzCredit> ArtistCredit { get; init; } = [];

    [JsonPropertyName("recording")]
    public MusicBrainzDiscRecording? Recording { get; init; }
}

/// <summary>
/// The recording of a track.
/// </summary>
public sealed class MusicBrainzDiscRecording
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("artist-credit")]
    public IReadOnlyList<MusicBrainzCredit> ArtistCredit { get; init; } = [];
}

/// <summary>
/// One artist of an artist credit with its MusicBrainz artist and the phrase that joins it to the next
/// (e.g. <c> &amp; </c>).
/// </summary>
public sealed class MusicBrainzCredit
{
    /// <summary>
    /// The name as credited.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("joinphrase")]
    public string? JoinPhrase { get; init; }

    [JsonPropertyName("artist")]
    public MusicBrainzCreditArtist? Artist { get; init; }
}

/// <summary>
/// The MusicBrainz artist of an artist credit.
/// </summary>
public sealed class MusicBrainzCreditArtist
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}
