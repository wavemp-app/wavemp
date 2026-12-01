using WaveMP.Core.Metadata.Texts;

namespace WaveMP.Core.Metadata.Tags;

/// <summary>
/// Reads and writes the mood of a file. The common tag of TagLib# has no mood, so each kind of tag is asked for the
/// field the common taggers (e.g. MusicBrainz Picard, Mp3tag) use:
/// <list type="bullet">
/// <item>Vorbis comments (FLAC, Ogg): the field <c>MOOD</c>.</item>
/// <item>MP4: the freeform atom <c>MOOD</c> of <c>com.apple.iTunes</c>.</item>
/// <item>ID3v2 (MP3, WAV, AIFF): the frame <c>TMOO</c>, otherwise the user text frame <c>MOOD</c>, which taggers
/// write into ID3v2.3 tags that do not know <c>TMOO</c>.</item>
/// <item>ASF (WMA): the attribute <c>WM/Mood</c>.</item>
/// <item>APE (Monkey's Audio, WavPack, Musepack): the item <c>Mood</c>.</item>
/// </list>
/// The first kind of tag of the file that holds a mood wins, in this order. Other files (e.g. Matroska videos) get
/// their mood from ffprobe.
/// </summary>
internal static class MoodFields
{
    private const string Mean = "com.apple.iTunes";
    private const string VorbisName = "MOOD";
    private const string Mp4Name = "MOOD";
    private const string Id3FrameId = "TMOO";
    private const string Id3UserTextName = "MOOD";
    private const string AsfName = "WM/Mood";
    private const string ApeName = "Mood";

    /// <summary>
    /// Most values of an MP4 field, or user text frames of an ID3v2 tag, that are removed one by one.
    /// </summary>
    private const int MaxValues = 64;

    /// <summary>
    /// The first mood of the file, normalized (see <see cref="MetadataText"/>); <c>null</c> if it has none.
    /// </summary>
    public static string? ReadFirst(TagLib.File file)
    {
        return ReadAll(file).Select(MetadataText.Normalize).OfType<string>().FirstOrDefault();
    }

    /// <summary>
    /// All values of the mood field of the first kind of tag that holds one, as they are in the file.
    /// </summary>
    public static IReadOnlyList<string> ReadAll(TagLib.File file)
    {
        foreach (Func<TagLib.File, string[]> read in Readers)
        {
            string[] values = [.. read(file).Where(value => !string.IsNullOrWhiteSpace(value))];
            if (values.Length > 0)
            {
                return values;
            }
        }

        return [];
    }

    /// <summary>
    /// Writes the mood into every kind of tag of <see cref="ReadAll"/> the file has; <c>null</c> removes it. In ID3v2
    /// tags it goes into <c>TMOO</c>, and a user text frame <c>MOOD</c> is removed, so no old value is read instead.
    /// </summary>
    public static void Write(TagLib.File file, string? mood)
    {
        string[] values = mood is null ? [] : [mood];
        if (file.GetTag(TagLib.TagTypes.Xiph, false) is TagLib.Ogg.XiphComment xiph)
        {
            if (values.Length > 0)
            {
                xiph.SetField(VorbisName, values);
            }
            else
            {
                xiph.RemoveField(VorbisName);
            }
        }

        if (file.GetTag(TagLib.TagTypes.Apple, false) is TagLib.Mpeg4.AppleTag apple)
        {
            // One call removes one value of the box only; a bound guards against a box that does not go.
            for (int attempt = 0;
                attempt < MaxValues && apple.GetDashBoxes(Mean, Mp4Name) is { Length: > 0 };
                attempt++)
            {
                apple.SetDashBox(Mean, Mp4Name, string.Empty);
            }

            if (values.Length > 0)
            {
                apple.SetDashBoxes(Mean, Mp4Name, values);
            }
        }

        if (file.GetTag(TagLib.TagTypes.Id3v2, false) is TagLib.Id3v2.Tag id3)
        {
            id3.RemoveFrames(Id3FrameId);
            for (int attempt = 0; attempt < MaxValues && UserText(id3) is { } userText; attempt++)
            {
                id3.RemoveFrame(userText);
            }

            if (values.Length > 0)
            {
                TagLib.Id3v2.TextInformationFrame.Get(id3, Id3FrameId, true).Text = values;
            }
        }

        if (file.GetTag(TagLib.TagTypes.Asf, false) is TagLib.Asf.Tag asf)
        {
            if (values.Length > 0)
            {
                asf.SetDescriptorString(values[0], AsfName);
            }
            else
            {
                asf.RemoveDescriptors(AsfName);
            }
        }

        if (file.GetTag(TagLib.TagTypes.Ape, false) is TagLib.Ape.Tag ape)
        {
            if (values.Length > 0)
            {
                ape.SetValue(ApeName, values);
            }
            else
            {
                ape.RemoveItem(ApeName);
            }
        }
    }

    /// <summary>
    /// The user text frame of the mood; taggers spell its description in different cases.
    /// </summary>
    private static TagLib.Id3v2.UserTextInformationFrame? UserText(TagLib.Id3v2.Tag tag)
    {
        return TagLib.Id3v2.UserTextInformationFrame.Get(
            tag,
            Id3UserTextName,
            TagLib.Id3v2.Tag.DefaultEncoding,
            false,
            false);
    }

    private static IEnumerable<Func<TagLib.File, string[]>> Readers =>
    [
        file => (file.GetTag(TagLib.TagTypes.Xiph, false) as TagLib.Ogg.XiphComment)?.GetField(VorbisName) ?? [],
        file => (file.GetTag(TagLib.TagTypes.Apple, false) as TagLib.Mpeg4.AppleTag)?.GetDashBoxes(Mean, Mp4Name)
            ?? [],
        file => file.GetTag(TagLib.TagTypes.Id3v2, false) is TagLib.Id3v2.Tag id3
            ? TagLib.Id3v2.TextInformationFrame.Get(id3, Id3FrameId, false)?.Text is { Length: > 0 } frame
                ? frame
                : UserText(id3)?.Text ?? []
            : [],
        file => (file.GetTag(TagLib.TagTypes.Asf, false) as TagLib.Asf.Tag)?.GetDescriptorString(AsfName)
            is { } text
                ? [text]
                : [],
        file => (file.GetTag(TagLib.TagTypes.Ape, false) as TagLib.Ape.Tag)?.GetItem(ApeName)?.ToStringArray() ?? [],
    ];
}
