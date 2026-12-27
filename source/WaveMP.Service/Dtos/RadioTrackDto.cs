namespace WaveMP.Service.Dtos;

/// <summary>
/// A song a radio chose, with how the client plays it.
/// </summary>
public sealed class RadioTrackDto
{
    /// <summary>
    /// The song.
    /// </summary>
    public required TrackDto Track { get; init; }

    /// <summary>
    /// How the client plays the song, as GetTrackPlayback answers for the formats of the request, with the signed
    /// stream URL. The URL expires (expiresAt); clients ask GetTrackPlayback again for a song whose URL has expired
    /// when it is due.
    /// </summary>
    public required TrackPlaybackDto Playback { get; init; }

    /// <summary>
    /// Why the radio chose the song; clients show it translated.
    /// </summary>
    public required RadioReasonDto Reason { get; init; }
}
