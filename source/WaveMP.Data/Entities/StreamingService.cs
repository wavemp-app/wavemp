namespace WaveMP.Data.Entities;

/// <summary>
/// A streaming service whose account a profile connects (see <see cref="StreamingConnection"/>). Apple Music has no
/// stored connection: on the web the browser signs in to it directly.
/// </summary>
public enum StreamingService
{
    Spotify,
}
