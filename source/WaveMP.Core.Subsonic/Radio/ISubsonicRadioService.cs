using WaveMP.Core.Subsonic.Authentication;
using WaveMP.Core.Subsonic.Requests;
using WaveMP.Core.Subsonic.Responses;

namespace WaveMP.Core.Subsonic.Radio;

/// <summary>
/// The radio of WaveMP for Subsonic apps: <c>getSimilarSongs</c> (from an artist, an album or a song) and
/// <c>getSimilarSongs2</c> (from an artist) answer with the songs the radio of the profile chooses.
/// </summary>
public interface ISubsonicRadioService
{
    /// <summary>
    /// <c>getSimilarSongs</c> (<paramref name="byArtistOnly"/> <c>false</c>: the id names a song, an album or an
    /// artist) or <c>getSimilarSongs2</c> (<c>true</c>: the id names an artist): at most <c>count</c> songs (50 if
    /// missing, at most <see cref="SubsonicRadioService.MaxCount"/>).
    /// </summary>
    Task<SubsonicResponse> GetSimilarSongsAsync(
        SubsonicUser user,
        SubsonicParameters parameters,
        bool byArtistOnly,
        CancellationToken cancellationToken = default);
}
