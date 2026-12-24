using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.Transcoding.Processes;

namespace WaveMP.Core.CdRips.Encodings;

internal sealed class FlacEncoder(
    IFfmpegCommandRunner ffmpeg,
    IOptions<CdRipOptions> options,
    ILogger<FlacEncoder> logger) : IFlacEncoder
{
    public async Task<FlacEncodeStatus> EncodeAsync(
        string wavePath,
        string flacPath,
        FlacTags tags,
        CancellationToken cancellationToken = default)
    {
        TryDelete(flacPath);
        FfmpegCommandResult result = await ffmpeg.RunAsync(
            Arguments(wavePath, flacPath),
            options.Value.EncodingTimeout,
            cancellationToken);
        if (!result.Started)
        {
            logger.LogWarning("ffmpeg cannot be started; the track {WavePath} waits", wavePath);
            return FlacEncodeStatus.Unavailable;
        }

        if (!result.Succeeded || !File.Exists(flacPath))
        {
            logger.LogWarning(
                "The track {WavePath} could not be encoded (exit code {ExitCode}): {Error}",
                wavePath,
                result.ExitCode,
                result.ErrorOutput);
            TryDelete(flacPath);
            return FlacEncodeStatus.Failed;
        }

        try
        {
            WriteTags(flacPath, tags);
            return FlacEncodeStatus.Encoded;
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or TagLib.CorruptFileException
            or TagLib.UnsupportedFormatException)
        {
            logger.LogWarning(exception, "The tags of {FlacPath} could not be written", flacPath);
            TryDelete(flacPath);
            return FlacEncodeStatus.Failed;
        }
    }

    /// <summary>
    /// The arguments of ffmpeg: the first audio stream of the WAV file as FLAC, without the metadata of the WAV file.
    /// </summary>
    internal static IReadOnlyList<string> Arguments(string wavePath, string flacPath)
    {
        return
        [
            "-hide_banner", "-nostdin", "-loglevel", "error", "-y",
            "-i", wavePath,
            "-map", "0:a:0", "-map_metadata", "-1",
            "-c:a", "flac", "-compression_level", "5",
            "-f", "flac", flacPath,
        ];
    }

    /// <summary>
    /// Writes the tags as Vorbis comments with the names of MusicBrainz Picard: several artists also go into ARTISTS
    /// and ALBUMARTISTS, which WaveMP reads as separate artists.
    /// </summary>
    internal static void WriteTags(string flacPath, FlacTags tags)
    {
        using var file = TagLib.File.Create(flacPath);
        var comment = (TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph, true);
        DiscMetadata disc = tags.Disc;
        DiscTrackMetadata track = tags.Track;
        Set(comment, "TITLE", track.Title);
        SetCredit(comment, "ARTIST", "ARTISTS", "MUSICBRAINZ_ARTISTID", track.Artist);
        Set(comment, "ALBUM", disc.Album);
        SetCredit(comment, "ALBUMARTIST", "ALBUMARTISTS", "MUSICBRAINZ_ALBUMARTISTID", disc.AlbumArtist);
        Set(comment, "TRACKNUMBER", Number(tags.TrackNumber));
        Set(comment, "TRACKTOTAL", Number(tags.TrackCount));
        Set(comment, "DISCNUMBER", disc.DiscNumber is { } discNumber ? Number(discNumber) : null);
        Set(comment, "DISCTOTAL", disc.DiscCount is { } discCount ? Number(discCount) : null);
        Set(comment, "DATE", disc.Date);
        Set(comment, "COMPILATION", disc.IsCompilation ? "1" : null);
        Set(comment, "MUSICBRAINZ_TRACKID", track.RecordingId?.ToString("D"));
        Set(comment, "MUSICBRAINZ_RELEASETRACKID", track.ReleaseTrackId?.ToString("D"));
        Set(comment, "MUSICBRAINZ_ALBUMID", disc.ReleaseId?.ToString("D"));
        Set(comment, "MUSICBRAINZ_DISCID", tags.DiscId);
        file.Save();
    }

    private static void SetCredit(
        TagLib.Ogg.XiphComment comment,
        string field,
        string multiField,
        string idField,
        DiscCredit? credit)
    {
        Set(comment, field, credit?.Text);
        comment.SetField(multiField, credit is { Names.Count: > 1 } ? [.. credit.Names] : []);
        comment.SetField(idField, credit is null ? [] : [.. credit.MusicBrainzIds.Select(id => id.ToString("D"))]);
    }

    private static void Set(TagLib.Ogg.XiphComment comment, string field, string? value)
    {
        comment.SetField(field, string.IsNullOrWhiteSpace(value) ? [] : [value]);
    }

    private static string Number(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The file {Path} could not be deleted", path);
        }
    }
}
