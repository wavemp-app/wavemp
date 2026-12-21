namespace WaveMP.Core.Streaming.Options;

/// <summary>
/// Settings of the streaming (configuration section <c>Streaming</c>, e.g. <c>Streaming__SignedUrlLifetime</c>).
/// </summary>
public sealed class StreamingOptions
{
    public const string SectionName = "Streaming";

    /// <summary>
    /// How long a signed media URL stays valid after it was issued, on top of the duration of the track, so range
    /// requests keep working while the track plays.
    /// </summary>
    public TimeSpan SignedUrlLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// How long a signed media URL for a casting device stays valid after it was issued, on top of the duration of the
    /// track. Longer than <see cref="SignedUrlLifetime"/>, because the device keeps the URL while it waits paused.
    /// </summary>
    public TimeSpan CastSignedUrlLifetime { get; set; } = TimeSpan.FromHours(6);

    /// <summary>
    /// How long a signed URL of a preview stays valid after it was issued
    /// (<see cref="Signatures.MediaUrlTarget.Preview"/>), e.g. of a picture the online lookup of artist pictures found.
    /// </summary>
    public TimeSpan PreviewSignedUrlLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Upper limit of the validity of a signed media URL, also for very long tracks.
    /// </summary>
    public TimeSpan MaxSignedUrlLifetime { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// How far the clock of a client may be ahead of the server, e.g. for the start of a play in the history.
    /// </summary>
    public TimeSpan MaxClockSkew { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How old a play may be when the client reports it, e.g. after the app was offline.
    /// </summary>
    public TimeSpan HistoryMaxAge { get; set; } = TimeSpan.FromDays(7);

    /// <summary>
    /// How long a song counts as streamed after the last response that sent one of its files ended, since players load
    /// a song in several requests with pauses in between. Files of a song that is streamed do not move.
    /// </summary>
    public TimeSpan StreamUsageWindow { get; set; } = TimeSpan.FromSeconds(30);
}
