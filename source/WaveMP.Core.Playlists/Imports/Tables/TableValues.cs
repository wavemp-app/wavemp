using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Reads the values of the cells of an imported table as the fields of WaveMP need them.
/// </summary>
internal static partial class TableValues
{
    /// <summary>
    /// The duration of a value: milliseconds for a column in milliseconds or with the unit <c>ms</c>, seconds with the
    /// unit <c>s</c>, <c>[h:]m:ss</c>, ISO 8601 (<c>PT3M5S</c>), or seconds (a number of more than 10000 counts as
    /// milliseconds); <c>null</c> if it is none of them or not positive.
    /// </summary>
    public static TimeSpan? Duration(string? value, bool milliseconds)
    {
        string? text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.StartsWith("PT", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var iso = XmlConvert.ToTimeSpan(text.ToUpperInvariant());
                return iso > TimeSpan.Zero ? iso : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        if (text.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
        {
            return Positive(text[..^2], true);
        }

        if (text.EndsWith('s') || text.EndsWith('S'))
        {
            return Positive(text[..^1], false);
        }

        if (text.Contains(':', StringComparison.Ordinal))
        {
            double total = 0;
            foreach (string part in text.Split(':'))
            {
                if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || number < 0)
                {
                    return null;
                }

                total = (total * 60) + number;
            }

            return total > 0 && total < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(total) : null;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount))
        {
            return null;
        }

        return Positive(text, milliseconds || amount > 10_000);
    }

    /// <summary>
    /// The first whole number of a value, e.g. 3 of <c>3/12</c>; <c>null</c> without one or if it is not positive.
    /// </summary>
    public static int? Number(string? value)
    {
        Match match = value is null ? Match.Empty : NumberPattern().Match(value);
        return match.Success
            && int.TryParse(match.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            && number > 0
                ? number
                : null;
    }

    /// <summary>
    /// The year of a value: a year alone or the year of a date such as <c>2013-05-17</c> or <c>17.05.2013</c>;
    /// <c>null</c> without a year from 1000 to 9999.
    /// </summary>
    public static int? Year(string? value)
    {
        Match match = value is null ? Match.Empty : YearPattern().Match(value);
        return match.Success ? int.Parse(match.Value, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>
    /// The artists of the values: each value is one artist, unless it separates several with commas and escapes the
    /// commas of their names with a backslash (<c>A\, B, C</c> names "A, B" and "C"). Empty values are left out.
    /// </summary>
    public static IReadOnlyList<string> Artists(IEnumerable<string> values)
    {
        List<string> artists = [];
        foreach (string value in values)
        {
            if (!value.Contains("\\,", StringComparison.Ordinal))
            {
                if (ImportTexts.Clean(value) is { } artist)
                {
                    artists.Add(artist);
                }

                continue;
            }

            StringBuilder current = new();
            for (int index = 0; index < value.Length; index++)
            {
                if (value[index] == '\\' && index + 1 < value.Length && value[index + 1] == ',')
                {
                    current.Append(',');
                    index++;
                }
                else if (value[index] == ',')
                {
                    Add(current);
                }
                else
                {
                    current.Append(value[index]);
                }
            }

            Add(current);
        }

        return artists;

        void Add(StringBuilder current)
        {
            if (ImportTexts.Clean(current.ToString()) is { } artist)
            {
                artists.Add(artist);
            }

            current.Clear();
        }
    }

    private static TimeSpan? Positive(string number, bool milliseconds)
    {
        if (!double.TryParse(number.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double amount)
            || amount <= 0)
        {
            return null;
        }

        if (milliseconds)
        {
            return amount < TimeSpan.MaxValue.TotalMilliseconds ? TimeSpan.FromMilliseconds(amount) : null;
        }

        return amount < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(amount) : null;
    }

    [GeneratedRegex(@"\d+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"(?<!\d)[1-9]\d{3}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex YearPattern();
}
