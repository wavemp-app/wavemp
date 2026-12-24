namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// International Standard Recording Codes (ISO 3901): 12 characters, two letters of the country, three letters or
/// digits of the registrant, two digits of the year and five digits of the recording, e.g. <c>USRC17607839</c>.
/// </summary>
internal static class Isrcs
{
    public const int Length = 12;

    /// <summary>
    /// The code in capitals without hyphens and spaces (as some sources write it, e.g. <c>US-RC1-76-07839</c>);
    /// <c>null</c> if it is no valid code.
    /// </summary>
    public static string? Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 2 * Length)
        {
            return null;
        }

        string compact = string.Concat(code.Where(character => character is not ('-' or ' ')))
            .ToUpperInvariant();
        return compact.Length == Length
            && compact[..2].All(char.IsAsciiLetterUpper)
            && compact[2..5].All(char.IsAsciiLetterOrDigit)
            && compact[5..].All(char.IsAsciiDigit)
            ? compact
            : null;
    }
}
