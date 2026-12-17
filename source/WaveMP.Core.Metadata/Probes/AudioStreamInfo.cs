namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// An audio stream. <paramref name="BitDepth"/> is only known for lossless codecs. <paramref name="CodecTag"/> is
/// the code of the stream in its container, e.g. <c>mp4a</c> or <c>drms</c> (see
/// <see cref="Codecs.ProtectedCodecTags"/>).
/// </summary>
public sealed record AudioStreamInfo(
    string? Codec,
    long? Bitrate,
    int? SampleRate,
    int? Channels,
    int? BitDepth,
    string? CodecTag = null);
