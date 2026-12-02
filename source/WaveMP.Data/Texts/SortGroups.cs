using System.Text;

namespace WaveMP.Data.Texts;

/// <summary>
/// The group a sorted entry is filed under in its list, taken from the same normalized key the list is sorted by (see
/// <see cref="NameKeys"/>): the first letter or digit of the key in upper case, with compatibility forms folded to
/// their plain letter or digit (e.g. a full-width or mathematical "A" to "A"). Symbols, emojis and punctuation at the
/// start do not count, since the key has none of them, so "Chillout" behind an emoji is filed under "C" and "2Pac"
/// under "2". Letters of other scripts are their own groups (e.g. "Ж"). Only a key without any letter or digit (a name
/// of symbols only, or no name) is filed under <see cref="Other"/>, which the lists always put last. Stored with the
/// entries, so the database sorts by group and key and a group can never be split; never shown as text of its own.
/// </summary>
public static class SortGroups
{
    /// <summary>
    /// The group of keys without any letter or digit.
    /// </summary>
    public const string Other = "#";

    /// <summary>
    /// Longest group: one character, which may take two UTF-16 code units.
    /// </summary>
    public const int MaxLength = 8;

    /// <summary>
    /// The group of a normalized key; <see cref="Other"/> for <c>null</c>, an empty key and keys without a letter or
    /// digit.
    /// </summary>
    public static string Of(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return Other;
        }

        foreach (Rune rune in key.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
            {
                return Rune.ToUpperInvariant(Plain(rune)).ToString();
            }
        }

        return Other;
    }

    /// <summary>
    /// The group of a name: the group of its normalized key.
    /// </summary>
    public static string OfName(string? name)
    {
        return Of(NameKeys.Of(name));
    }

    /// <summary>
    /// The plain letter or digit of a compatibility form and the letter without its accents; any other letter or digit
    /// stays as it is.
    /// </summary>
    private static Rune Plain(Rune rune)
    {
        string decomposed = rune.ToString().Normalize(NormalizationForm.FormKD);
        foreach (Rune part in decomposed.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(part))
            {
                return part;
            }
        }

        return rune;
    }
}
