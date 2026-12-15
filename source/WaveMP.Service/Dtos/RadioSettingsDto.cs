namespace WaveMP.Service.Dtos;

/// <summary>
/// The radios of the current profile (see SelectMyRadioTracks).
/// </summary>
public sealed class RadioSettingsDto
{
    /// <summary>
    /// Whether a thumbs down on the song a radio plays skips to the next song of the radio at once; true by default.
    /// While false, the song plays on and the thumbs down only keeps it out of later choices. Either way a song with
    /// the thumbs down leaves the songs the radio keeps waiting. Albums, playlists and the queue never skip because of
    /// a thumbs down.
    /// </summary>
    public required bool SkipDisliked { get; init; }
}
