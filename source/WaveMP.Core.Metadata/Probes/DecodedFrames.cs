namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// How many frames ffmpeg could decode from the start of a media file (see
/// <see cref="IMediaProber.DecodeStartAsync"/>).
/// </summary>
/// <param name="Audio">Decoded frames of the audio streams.</param>
/// <param name="Video">Decoded frames of the video streams that are no attached picture (a cover does not
/// count).</param>
public sealed record DecodedFrames(int Audio, int Video);
