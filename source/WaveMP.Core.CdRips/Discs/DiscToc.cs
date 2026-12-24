using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace WaveMP.Core.CdRips.Discs;

/// <summary>
/// The table of contents of the audio session of a CD: the number of its first audio track, where each audio track
/// starts and where the lead-out starts, in sectors of 1/75 second counted with the 150 sectors of the lead-in (as
/// libdiscid and MusicBrainz count them). A data track of an enhanced CD is not part of it; its lead-out is the end of
/// the audio session. Pure.
/// </summary>
/// <param name="FirstTrack">The number of the first audio track, usually 1.</param>
/// <param name="LeadOutOffset">The start of the lead-out.</param>
/// <param name="TrackOffsets">The start of each audio track, in their order.</param>
public sealed record DiscToc(int FirstTrack, int LeadOutOffset, IReadOnlyList<int> TrackOffsets)
{
    /// <summary>
    /// The sectors of the lead-in that every offset includes.
    /// </summary>
    public const int LeadInSectors = 150;

    public const int SectorsPerSecond = 75;

    /// <summary>
    /// The bytes of audio in one sector: 588 stereo samples of 16 bits at 44.1 kHz.
    /// </summary>
    public const int BytesPerSector = 2352;

    /// <summary>
    /// The highest number of a track on a CD.
    /// </summary>
    public const int MaxTrackNumber = 99;

    /// <summary>
    /// The latest start of the lead-out: 100 minutes, more than any CD holds.
    /// </summary>
    public const int MaxLeadOutOffset = LeadInSectors + (100 * 60 * SectorsPerSecond);

    /// <summary>
    /// The number of the last audio track.
    /// </summary>
    public int LastTrack => FirstTrack + TrackOffsets.Count - 1;

    /// <summary>
    /// What is wrong with the table of contents, or <c>null</c> if it describes a disc.
    /// </summary>
    public DiscTocProblem? Check()
    {
        if (FirstTrack is < 1 or > MaxTrackNumber)
        {
            return DiscTocProblem.FirstTrackOutOfRange;
        }

        if (TrackOffsets.Count == 0)
        {
            return DiscTocProblem.NoTracks;
        }

        if (LastTrack > MaxTrackNumber)
        {
            return DiscTocProblem.TooManyTracks;
        }

        int previous = LeadInSectors - 1;
        foreach (int offset in TrackOffsets)
        {
            if (offset <= previous)
            {
                return DiscTocProblem.OffsetsNotAscending;
            }

            previous = offset;
        }

        return LeadOutOffset <= previous || LeadOutOffset > MaxLeadOutOffset
            ? DiscTocProblem.LeadOutOutOfRange
            : null;
    }

    /// <summary>
    /// The length of the track at <paramref name="index"/> (from 0) in sectors: up to the next track or the lead-out.
    /// </summary>
    public int SectorsOf(int index)
    {
        int end = index + 1 < TrackOffsets.Count ? TrackOffsets[index + 1] : LeadOutOffset;
        return end - TrackOffsets[index];
    }

    /// <summary>
    /// The disc ID of MusicBrainz: SHA-1 over the text of the first and the last track number (two hexadecimal
    /// digits each) and of 100 offsets (eight hexadecimal digits each, upper case): the lead-out, then the offset of
    /// each track number from 1 to 99, 0 for numbers without a track. The 20 bytes are written in base64 with
    /// <c>.</c>, <c>_</c> and <c>-</c> instead of <c>+</c>, <c>/</c> and <c>=</c> (28 characters). Only for a table of
    /// contents without a <see cref="Check"/> problem.
    /// </summary>
    public string DiscId()
    {
        StringBuilder text = new(4 + (100 * 8));
        text.Append(CultureInfo.InvariantCulture, $"{FirstTrack:X2}{LastTrack:X2}{LeadOutOffset:X8}");
        for (int number = 1; number <= MaxTrackNumber; number++)
        {
            int index = number - FirstTrack;
            int offset = index >= 0 && index < TrackOffsets.Count ? TrackOffsets[index] : 0;
            text.Append(CultureInfo.InvariantCulture, $"{offset:X8}");
        }

        byte[] hash = SHA1.HashData(Encoding.ASCII.GetBytes(text.ToString()));
        return Convert.ToBase64String(hash).Replace('+', '.').Replace('/', '_').Replace('=', '-');
    }

    /// <summary>
    /// The table of contents for the fuzzy lookup of MusicBrainz (parameter <c>toc</c>): the first track, the last
    /// track, the lead-out and the offset of each track, in decimal, joined by <c>+</c>.
    /// </summary>
    public string LookupText()
    {
        return string.Join(
            '+',
            new[] { FirstTrack, LastTrack, LeadOutOffset }
                .Concat(TrackOffsets)
                .Select(value => value.ToString(CultureInfo.InvariantCulture)));
    }
}
