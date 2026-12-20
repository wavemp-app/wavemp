namespace WaveMP.Service.Dtos;

/// <summary>
/// A release of MusicBrainz whose front cover from the Cover Art Archive may be the picture of a song or album. Its
/// preview comes from GetOnlineReleaseCover; SetTrackCoverFromRelease and SetAlbumCoverFromRelease apply it.
/// </summary>
public sealed class PictureCandidateDto
{
    /// <summary>
    /// The MusicBrainz id (MBID) of the release.
    /// </summary>
    public required Guid ReleaseId { get; init; }

    /// <summary>
    /// Title of the release.
    /// </summary>
    public string? Album { get; init; }

    /// <summary>
    /// Artist of the release.
    /// </summary>
    public string? Artist { get; init; }

    /// <summary>
    /// Date of the release: <c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>.
    /// </summary>
    public string? Date { get; init; }

    /// <summary>
    /// Country of the release as ISO 3166-1 code, e.g. <c>GB</c>; <c>XW</c> stands for worldwide.
    /// </summary>
    public string? Country { get; init; }

    /// <summary>
    /// Format of its first medium as MusicBrainz names it, e.g. <c>CD</c>.
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// How well the release agrees with the song or album, 0 to 100.
    /// </summary>
    public required int Agreement { get; init; }
}
