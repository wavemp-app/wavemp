namespace WaveMP.Core.Metadata.Codecs;

/// <summary>
/// Recognizes streams protected by a copy protection (DRM) by the code of their sample entry that ffprobe reports as
/// <c>codec_tag_string</c>: <c>drms</c> and <c>drmi</c> for audio and video of the old protected purchases and
/// downloads of a music store (e.g. <c>.m4p</c>), <c>enca</c> and <c>encv</c> for encrypted audio and video of the
/// common encryption of MP4 files. Such files cannot be played; nothing tries to remove the protection.
/// </summary>
public static class ProtectedCodecTags
{
    private static readonly HashSet<string> _tags = new(StringComparer.OrdinalIgnoreCase)
    {
        "drms",
        "drmi",
        "enca",
        "encv",
    };

    public static bool IsProtected(string? codecTag)
    {
        return codecTag is not null && _tags.Contains(codecTag);
    }
}
