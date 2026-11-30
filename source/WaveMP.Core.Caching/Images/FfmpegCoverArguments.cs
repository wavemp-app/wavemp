using System.Globalization;
using System.Text;
using WaveMP.Core.Library.Covers;

namespace WaveMP.Core.Caching.Images;

/// <summary>
/// The arguments of ffmpeg that scale a picture read from standard input to WebP or JPEG pictures: the input is split
/// once per target, optionally cropped to a square around its center or to a chosen square section, and scaled to fit
/// into a square of the target size, keeping the aspect ratio and never enlarging it. Metadata (e.g. EXIF) is not
/// copied, and JPEG pictures carry no comment of the encoder either.
/// </summary>
internal static class FfmpegCoverArguments
{
    private const string SquareCrop = "crop='min(iw,ih)':'min(iw,ih)',";

    /// <summary>
    /// The quality scale of ffmpeg for JPEG pictures (2 to 31, lower is better): high quality for pictures that are
    /// kept, e.g. next to the media files.
    /// </summary>
    internal const string JpegQuality = "2";

    /// <summary>
    /// The demuxer of ffmpeg for a picture format, so that the content decides and never a file extension;
    /// <c>null</c> for other formats.
    /// </summary>
    public static string? DemuxerOf(string contentType)
    {
        return contentType switch
        {
            ImageFormats.Jpeg => "jpeg_pipe",
            ImageFormats.Png => "png_pipe",
            ImageFormats.WebP => "webp_pipe",
            ImageFormats.Gif => "gif",
            ImageFormats.Bmp => "bmp_pipe",
            _ => null,
        };
    }

    public static IReadOnlyList<string> Build(string demuxer, IReadOnlyList<CoverEncodeTarget> targets, int quality)
    {
        ArgumentOutOfRangeException.ThrowIfZero(targets.Count);

        // The quotes belong to the filter syntax of ffmpeg: min(iw,96) contains a comma.
        StringBuilder filter = new($"[0:v]split={targets.Count.ToString(CultureInfo.InvariantCulture)}");
        for (int index = 0; index < targets.Count; index++)
        {
            filter.Append(CultureInfo.InvariantCulture, $"[s{index}]");
        }

        for (int index = 0; index < targets.Count; index++)
        {
            int size = targets[index].MaxSize;
            filter.Append(CultureInfo.InvariantCulture, $";[s{index}]");
            if (targets[index].Crop is { } crop)
            {
                filter.Append(SectionCrop(crop));
            }
            else if (targets[index].Square)
            {
                // Without a position, crop keeps the center.
                filter.Append(SquareCrop);
            }

            filter.Append(CultureInfo.InvariantCulture, $"scale='min(iw,{size})':'min(ih,{size})'");
            filter.Append(":force_original_aspect_ratio=decrease:flags=lanczos");
            if (targets[index].Format == CoverEncodeFormat.Jpeg)
            {
                // JPEG has no transparency and needs full-range YUV.
                filter.Append(",format=yuvj420p");
            }

            filter.Append(CultureInfo.InvariantCulture, $"[o{index}]");
        }

        List<string> arguments =
        [
            "-hide_banner", "-loglevel", "error", "-nostdin", "-y",
            "-f", demuxer, "-i", "pipe:0",
            "-filter_complex", filter.ToString(),
        ];
        for (int index = 0; index < targets.Count; index++)
        {
            arguments.AddRange(
            [
                "-map", $"[o{index.ToString(CultureInfo.InvariantCulture)}]",
                "-frames:v", "1",
                "-map_metadata", "-1",
            ]);
            arguments.AddRange(targets[index].Format == CoverEncodeFormat.Jpeg
                ? ["-c:v", "mjpeg", "-q:v", JpegQuality, "-flags:v", "+bitexact", "-f", "mjpeg"]
                : ["-c:v", "libwebp", "-quality", quality.ToString(CultureInfo.InvariantCulture), "-f", "webp"]);
            arguments.Add(targets[index].OutputPath);
        }

        return arguments;
    }

    /// <summary>
    /// The crop filter of a square section: its side is the share of the shorter side (at least one pixel), its
    /// position the share of width and height, moved back into the picture where it would leave it.
    /// </summary>
    internal static string SectionCrop(CoverCrop crop)
    {
        string x = Fraction(crop.X, 0);
        string y = Fraction(crop.Y, 0);
        string size = Fraction(crop.Size, 0.0001);
        string side = $"max(1,trunc(min(iw,ih)*{size}))";
        return $"crop='{side}':'{side}':'min(max(0,trunc(iw*{x})),iw-ow)':'min(max(0,trunc(ih*{y})),ih-oh)',";
    }

    private static string Fraction(double value, double minimum)
    {
        double clamped = double.IsFinite(value) ? Math.Clamp(value, minimum, 1) : minimum;
        return clamped.ToString("0.######", CultureInfo.InvariantCulture);
    }
}
