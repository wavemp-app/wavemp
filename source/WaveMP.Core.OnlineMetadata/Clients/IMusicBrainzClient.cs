namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The search and the disc ID lookup of the MusicBrainz API (read-only, no API key) at the address of the settings.
/// Requests wait for their turn in the queue of MusicBrainz and are sent only while the online search is switched on.
/// Never throws for network errors; the answer says what happened.
/// </summary>
public interface IMusicBrainzClient
{
    /// <summary>
    /// Recordings that match the query (see <see cref="MusicBrainzQuery.Recording"/>), the most relevant first.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<MusicBrainzRecording>>> SearchRecordingsAsync(
        string query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases that match the query (see <see cref="MusicBrainzQuery.Release"/>), the most relevant first.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<MusicBrainzRelease>>> SearchReleasesAsync(
        string query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The releases that have the disc with the disc ID, with all their media, tracks, recordings and artists. If
    /// MusicBrainz does not know the disc ID, it looks for releases with a similar table of contents
    /// (<paramref name="toc"/>: first track, last track, lead-out and the offsets of the tracks, joined by <c>+</c>).
    /// A disc nobody knows yields an empty list; CD stubs are never asked for.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>>> LookUpDiscAsync(
        string discId,
        string toc,
        CancellationToken cancellationToken = default);
}
