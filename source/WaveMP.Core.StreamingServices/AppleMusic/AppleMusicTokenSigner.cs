using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Signs developer tokens of Apple Music: JSON Web Tokens with ES256, the key ID in the header and the team ID as
/// issuer, as Apple describes them for MusicKit. Nothing else is needed, so no JWT library is used.
/// </summary>
public static class AppleMusicTokenSigner
{
    /// <summary>
    /// The longest lifetime Apple accepts for a developer token (six months).
    /// </summary>
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(180);

    /// <summary>
    /// A developer token valid from <paramref name="issuedAt"/> to <paramref name="expiresAt"/>, or <c>null</c> if the
    /// private key cannot be read as a P-256 key.
    /// </summary>
    public static string? Sign(AppleMusicKey key, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
    {
        using ECDsa? algorithm = Import(key.PrivateKey);
        if (algorithm is null)
        {
            return null;
        }

        string header = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["alg"] = "ES256",
            ["kid"] = key.KeyId,
        }));
        string payload = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = key.TeamId,
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            ["exp"] = expiresAt.ToUnixTimeSeconds(),
        }));
        string signed = $"{header}.{payload}";

        // JWS (RFC 7518) wants the two numbers of the signature side by side, which is the default format of .NET.
        byte[] signature = algorithm.SignData(
            Encoding.ASCII.GetBytes(signed),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signed}.{Encode(signature)}";
    }

    /// <summary>
    /// Whether the private key is a P-256 key in PEM format, the kind Apple issues for MusicKit.
    /// </summary>
    public static bool IsValidKey(string privateKey)
    {
        using ECDsa? algorithm = Import(privateKey);
        return algorithm is not null;
    }

    private static ECDsa? Import(string privateKey)
    {
        var algorithm = ECDsa.Create();
        try
        {
            algorithm.ImportFromPem(privateKey);
            if (algorithm.KeySize == 256)
            {
                return algorithm;
            }
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            // Not a usable key; the caller reports it.
        }

        algorithm.Dispose();
        return null;
    }

    private static string Encode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
