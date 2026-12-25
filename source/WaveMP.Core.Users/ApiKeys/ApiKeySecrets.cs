using System.Security.Cryptography;
using System.Text;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The personal API keys themselves: <see cref="Prefix"/> followed by random letters and digits, long enough to need
/// no further protection against guessing. Only their hash is stored.
/// </summary>
public static class ApiKeySecrets
{
    /// <summary>
    /// The start of every key; makes keys easy to recognize, e.g. by secret scanners.
    /// </summary>
    public const string Prefix = "wmp_";

    /// <summary>
    /// Number of random characters after <see cref="Prefix"/>; with 62 possible characters about 238 bits of chance.
    /// </summary>
    public const int RandomLength = 40;

    /// <summary>
    /// Number of characters of a key that are kept and shown to recognize it: the prefix and 8 random characters.
    /// </summary>
    public const int VisibleLength = 12;

    /// <summary>
    /// Length of a whole key.
    /// </summary>
    public const int Length = 44;

    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public static string Generate()
    {
        return Prefix + RandomNumberGenerator.GetString(Alphabet, RandomLength);
    }

    /// <summary>
    /// Whether the text has the form of a key; anything else is rejected without a look into the database.
    /// </summary>
    public static bool HasValidForm(string? key)
    {
        return key is { Length: Length }
            && key.StartsWith(Prefix, StringComparison.Ordinal)
            && !key.AsSpan(Prefix.Length).ContainsAnyExcept(Alphabet);
    }

    /// <summary>
    /// SHA-256 of the key as lower-case hex: finds the key of a request. The key is random and long, so a fast hash is
    /// enough.
    /// </summary>
    public static string Hash(string key)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    /// <summary>
    /// Whether the stored hash is the hash of the key, compared in constant time: the lookup by the hash in the
    /// database finds the key, this comparison decides.
    /// </summary>
    public static bool Matches(string key, string storedHash)
    {
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(key)),
            Encoding.ASCII.GetBytes(storedHash));
    }

    /// <summary>
    /// The start of the key that is shown to recognize it.
    /// </summary>
    public static string VisiblePart(string key)
    {
        return key[..Math.Min(VisibleLength, key.Length)];
    }
}
