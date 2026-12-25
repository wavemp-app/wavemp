using System.Globalization;
using System.Text.Json;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// Reads the values of the JSON answers of media servers leniently: a value of another type counts as missing.
/// </summary>
internal static class MediaServerJson
{
    public static JsonElement? Child(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value
            : null;
    }

    public static IEnumerable<JsonElement> Items(JsonElement element, string name)
    {
        return Child(element, name) is { ValueKind: JsonValueKind.Array } array
            ? array.EnumerateArray()
            : [];
    }

    /// <summary>
    /// A text, trimmed; <c>null</c> if missing or empty. Numbers count as text (ids of some servers are numbers).
    /// </summary>
    public static string? Text(JsonElement element, string name)
    {
        string? text = Child(element, name) switch
        {
            { ValueKind: JsonValueKind.String } value => value.GetString(),
            { ValueKind: JsonValueKind.Number } value => value.GetRawText(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public static long? Number(JsonElement element, string name)
    {
        return Child(element, name) switch
        {
            { ValueKind: JsonValueKind.Number } value when value.TryGetInt64(out long number) => number,
            { ValueKind: JsonValueKind.Number } value when value.TryGetDouble(out double number)
                && number is >= long.MinValue and <= long.MaxValue => (long)Math.Round(number),
            { ValueKind: JsonValueKind.String } value when long.TryParse(
                value.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long number) => number,
            _ => null,
        };
    }

    public static double? Decimal(JsonElement element, string name)
    {
        return Child(element, name) switch
        {
            { ValueKind: JsonValueKind.Number } value when value.TryGetDouble(out double number) => number,
            { ValueKind: JsonValueKind.String } value when double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double number) => number,
            _ => null,
        };
    }

    public static bool Flag(JsonElement element, string name)
    {
        return Child(element, name) switch
        {
            { ValueKind: JsonValueKind.True } => true,
            { ValueKind: JsonValueKind.String } value => string.Equals(
                value.GetString(),
                "true",
                StringComparison.OrdinalIgnoreCase) || value.GetString() == "1",
            { ValueKind: JsonValueKind.Number } value => value.TryGetInt64(out long number) && number != 0,
            _ => false,
        };
    }

    public static DateTimeOffset? Date(JsonElement element, string name)
    {
        return Text(element, name) is { } text && DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset date)
            ? date
            : null;
    }

    /// <summary>
    /// A count of at least 0 that fits an <see cref="int"/>.
    /// </summary>
    public static int? Count(JsonElement element, string name)
    {
        return Number(element, name) is { } number and >= 0 ? (int)Math.Min(number, int.MaxValue) : null;
    }

    /// <summary>
    /// The artists, without empty and repeated names.
    /// </summary>
    public static IReadOnlyList<string> Names(IEnumerable<string?> names)
    {
        return [.. names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
