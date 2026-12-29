namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The genres of MusicBrainz for the lookup of missing genres: the search of recordings, the genres of a recording,
/// its release groups and its artists, and the list of all genres. Requests wait in the shared queue of MusicBrainz
/// and are only sent while the lookup is switched on (<see cref="OnlineGate.GenreLookup"/>). Never throws for network
/// errors; the answer says what happened.
/// </summary>
public interface IMusicBrainzGenreClient
{
    /// <summary>
    /// Recordings that match the query (see <see cref="MusicBrainzQuery.Recording"/>), the most relevant first.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<MusicBrainzRecording>>> SearchRecordingsAsync(
        string query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A recording with its genres, the release groups of its releases and its artists
    /// (<c>GET ws/2/recording/{id}?inc=genres+artist-credits+releases+release-groups</c>);
    /// <see cref="OnlineStatus.NotFound"/> if MusicBrainz does not know it.
    /// </summary>
    Task<OnlineResponse<MusicBrainzRecordingGenres>> GetRecordingAsync(
        Guid recordingId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The genres of a release group (<c>GET ws/2/release-group/{id}?inc=genres</c>), the most voted first; an empty
    /// list if MusicBrainz does not know it.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetReleaseGroupGenresAsync(
        Guid releaseGroupId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The genres of an artist (<c>GET ws/2/artist/{id}?inc=genres</c>), the most voted first; an empty list if
    /// MusicBrainz does not know it.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetArtistGenresAsync(
        Guid artistId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The names of all genres of MusicBrainz (<c>GET ws/2/genre/all?fmt=txt</c>), in alphabetical order.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<string>>> GetGenreNamesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// A genre of a service with the number of votes (MusicBrainz) or its weight (Last.fm, 0 to 100). Plain text.
/// </summary>
public sealed record OnlineGenre(string Name, int Count);

/// <summary>
/// A recording of MusicBrainz with what the lookup of genres needs.
/// </summary>
/// <param name="Id">The MusicBrainz id of the recording.</param>
/// <param name="Genres">Its genres, the most voted first.</param>
/// <param name="ReleaseGroupIds">The release groups of its releases, each once, in the order of MusicBrainz.</param>
/// <param name="ArtistIds">Its artists in the order of the credit.</param>
public sealed record MusicBrainzRecordingGenres(
    Guid Id,
    IReadOnlyList<OnlineGenre> Genres,
    IReadOnlyList<Guid> ReleaseGroupIds,
    IReadOnlyList<Guid> ArtistIds);
