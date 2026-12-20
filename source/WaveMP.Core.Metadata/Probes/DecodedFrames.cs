using WaveMP.Data.Entities;

namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// How many frames ffmpeg could decode from the start of a media file (see
/// <see cref="IMediaProber.DecodeStartAsync"/>).
/// </summary>
/// <param name="Audio">Decoded frames of the audio streams.</param>
/// <param name="Video">Decoded frames of the video streams that are no attached picture (a cover does not
/// count).</param>
public sealed record DecodedFrames(int Audio, int Video)
{
    /// <summary>
    /// Whether something of a media file of the kind can be played, by what was decoded of its start: an audio file
    /// needs decoded sound, a video decoded pictures or sound. ffprobe reports a stream for some damaged files, such as
    /// random bytes named <c>.flac</c>, of which not a single frame can be decoded; they are unreadable like the files
    /// ffprobe cannot read at all. <c>null</c> (ffprobe could not decode the file or took too long) decoded nothing.
    /// The import and the scan use the same rule.
    /// </summary>
    public static bool IsDecoded(DecodedFrames? frames, MediaFileKind kind)
    {
        return frames is not null
            && (kind == MediaFileKind.Audio ? frames.Audio > 0 : frames.Audio > 0 || frames.Video > 0);
    }
}
