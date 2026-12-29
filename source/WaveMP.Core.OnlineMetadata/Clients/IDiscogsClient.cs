using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The database of Discogs with the personal access token of the admin. The token is only sent in the header
/// <c>Authorization</c> to <c>api.discogs.com</c>, never in an address or a log. Requests are sent one after the other,
/// below 60 per minute, and only while the lookup of genres is switched on (<see cref="OnlineGate.GenreLookup"/>).
/// </summary>
public interface IDiscogsClient
{
    /// <summary>
    /// Releases with the track of the artist (<c>GET database/search?type=release&amp;artist=…&amp;track=…</c>, with
    /// the album as <c>release_title</c> if known), the most relevant first, with their genres and styles.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<DiscogsRelease>>> SearchReleasesAsync(
        string artist,
        string title,
        string? album,
        string token,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tests a token for the settings of services: asks Discogs who it belongs to (<c>GET oauth/identity</c>), which
    /// sends nothing about the library. 401 or 403 means Discogs refuses it. Sent whether the lookup is switched on or
    /// not (<see cref="OnlineGate.KeyTest"/>).
    /// </summary>
    Task<ServiceKeyTestResult> CheckTokenAsync(string token, CancellationToken cancellationToken = default);
}

/// <summary>
/// A release of Discogs with its genres (broad, e.g. Electronic) and styles (narrow, e.g. Synth-pop). Plain text.
/// </summary>
public sealed record DiscogsRelease(IReadOnlyList<string> Genres, IReadOnlyList<string> Styles);
