namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// A video stream, or the picture of a picture file, with the size it is shown in (a rotation by a quarter is
/// applied). <paramref name="PixelFormat"/> is the pixel format ffprobe reports, e.g. <c>yuv420p</c> or
/// <c>yuv420p10le</c>. <paramref name="CodecTag"/> is the code of the stream in its container, e.g. <c>avc1</c> or
/// <c>drmi</c> (see <see cref="Codecs.ProtectedCodecTags"/>).
/// </summary>
public sealed record VideoStreamInfo(
    string? Codec,
    int? Width,
    int? Height,
    long? Bitrate,
    string? PixelFormat = null,
    string? CodecTag = null);
