using System.Globalization;
using System.Text.Json;

namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// Reads the JSON output of <c>ffprobe -print_format json -show_format -show_streams</c>. ffprobe writes many
/// numbers as strings (e.g. <c>"bit_rate": "320000"</c>) and leaves out unknown values, so every value is read
/// leniently. The size of a video is the size it is shown in: a video turned by a quarter (the display matrix of
/// portrait videos from phones) has its width and height swapped.
/// </summary>
internal static class FfprobeOutputParser
{
    /// <summary>
    /// The technical information, or <c>null</c> if the output is no valid ffprobe JSON.
    /// </summary>
    public static MediaProbeResult? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            JsonElement format = root.TryGetProperty("format", out JsonElement value)
                && value.ValueKind == JsonValueKind.Object
                    ? value
                    : default;
            JsonElement[] streams = root.TryGetProperty("streams", out JsonElement list)
                && list.ValueKind == JsonValueKind.Array
                    ? [.. list.EnumerateArray().Where(stream => stream.ValueKind == JsonValueKind.Object)]
                    : [];

            JsonElement? audio = streams.Cast<JsonElement?>()
                .FirstOrDefault(stream => ReadString(stream!.Value, "codec_type") == "audio");
            JsonElement? video = streams.Cast<JsonElement?>()
                .FirstOrDefault(
                    stream => ReadString(stream!.Value, "codec_type") == "video" && !IsAttachedPicture(stream.Value));
            JsonElement? picture = streams.Cast<JsonElement?>()
                .FirstOrDefault(
                    stream => ReadString(stream!.Value, "codec_type") == "video" && IsAttachedPicture(stream.Value));

            Dictionary<string, string> tags = new(StringComparer.Ordinal);
            AddTags(tags, format);
            if (audio is { } audioStream)
            {
                AddTags(tags, audioStream);
            }

            double? seconds = ReadDouble(format, "duration");
            return new MediaProbeResult(
                ReadString(format, "format_name"),
                seconds is >= 0 and < 1e9 ? TimeSpan.FromSeconds(seconds.Value) : null,
                ReadLong(format, "bit_rate"),
                tags,
                audio is { } a
                    ? new AudioStreamInfo(
                        ReadString(a, "codec_name"),
                        ReadLong(a, "bit_rate"),
                        ReadInt(a, "sample_rate"),
                        ReadInt(a, "channels"),
                        Positive(ReadInt(a, "bits_per_raw_sample")) ?? Positive(ReadInt(a, "bits_per_sample")),
                        ReadString(a, "codec_tag_string"))
                    : null,
                video is { } v ? VideoOf(v) : null,
                picture is { } p
                    ? new PictureStreamInfo(ReadString(p, "codec_name"), ReadInt(p, "width"), ReadInt(p, "height"))
                    : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The decoded frames of the output of <c>ffprobe -count_frames -show_entries
    /// stream=codec_type,nb_read_frames:stream_disposition=attached_pic</c>, or <c>null</c> if the output is no valid
    /// ffprobe JSON. ffprobe leaves out <c>nb_read_frames</c> of a stream of which it decoded nothing.
    /// </summary>
    public static DecodedFrames? ParseDecodedFrames(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            int audio = 0;
            int video = 0;
            if (root.TryGetProperty("streams", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement stream in list.EnumerateArray())
                {
                    int frames = Math.Max(ReadInt(stream, "nb_read_frames") ?? 0, 0);
                    switch (ReadString(stream, "codec_type"))
                    {
                        case "audio":
                            audio += frames;
                            break;
                        case "video" when !IsAttachedPicture(stream):
                            video += frames;
                            break;
                    }
                }
            }

            return new DecodedFrames(audio, video);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static VideoStreamInfo VideoOf(JsonElement stream)
    {
        int? width = ReadInt(stream, "width");
        int? height = ReadInt(stream, "height");
        if (IsQuarterTurn(RotationOf(stream)))
        {
            (width, height) = (height, width);
        }

        return new VideoStreamInfo(
            ReadString(stream, "codec_name"),
            width,
            height,
            ReadLong(stream, "bit_rate"),
            ReadString(stream, "pix_fmt"),
            ReadString(stream, "codec_tag_string"));
    }

    /// <summary>
    /// The rotation of a video in degrees: from the display matrix in the side data (current ffprobe) or from the
    /// tag <c>rotate</c> (older files and ffprobe versions); 0 without either.
    /// </summary>
    private static double RotationOf(JsonElement stream)
    {
        if (stream.TryGetProperty("side_data_list", out JsonElement sideData)
            && sideData.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in sideData.EnumerateArray())
            {
                if (ReadDouble(entry, "rotation") is { } rotation)
                {
                    return rotation;
                }
            }
        }

        return stream.TryGetProperty("tags", out JsonElement tags) && ReadDouble(tags, "rotate") is { } tagged
            ? tagged
            : 0;
    }

    /// <summary>
    /// Whether a rotation turns the picture by a quarter (90 or 270 degrees, in either direction).
    /// </summary>
    private static bool IsQuarterTurn(double degrees)
    {
        return Math.Abs(Math.Round(degrees) % 180) == 90;
    }

    private static bool IsAttachedPicture(JsonElement stream)
    {
        return stream.TryGetProperty("disposition", out JsonElement disposition)
            && disposition.ValueKind == JsonValueKind.Object
            && ReadInt(disposition, "attached_pic") == 1;
    }

    private static void AddTags(Dictionary<string, string> tags, JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("tags", out JsonElement values)
            || values.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (JsonProperty tag in values.EnumerateObject())
        {
            if (tag.Value.ValueKind == JsonValueKind.String)
            {
                tags.TryAdd(tag.Name.ToLowerInvariant(), tag.Value.GetString()!);
            }
        }
    }

    private static string? ReadString(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }

    private static double? ReadDouble(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed) => parsed,
            _ => null,
        };
    }

    private static long? ReadLong(JsonElement element, string name)
    {
        double? value = ReadDouble(element, name);
        return value is >= 0 and <= long.MaxValue ? (long)value.Value : null;
    }

    private static int? ReadInt(JsonElement element, string name)
    {
        double? value = ReadDouble(element, name);
        return value is >= int.MinValue and <= int.MaxValue ? (int)value.Value : null;
    }

    private static int? Positive(int? value)
    {
        return value > 0 ? value : null;
    }
}
