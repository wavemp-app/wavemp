using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace WaveMP.Core.StreamingServices.Authorizations;

/// <summary>
/// Proof Key for Code Exchange (RFC 7636) with the method S256: a random verifier the server keeps and the challenge
/// derived from it that goes to the authorization; only who knows the verifier can trade the code for tokens.
/// </summary>
internal static class PkceCodes
{
    /// <summary>
    /// The method of the challenge.
    /// </summary>
    public const string Method = "S256";

    /// <summary>
    /// The length of a verifier, within the 43 to 128 characters RFC 7636 allows.
    /// </summary>
    public const int VerifierLength = 64;

    /// <summary>
    /// The unreserved characters of RFC 3986 a verifier consists of.
    /// </summary>
    private const string Unreserved = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~";

    /// <summary>
    /// A new random verifier from a cryptographic random number generator.
    /// </summary>
    public static string CreateVerifier()
    {
        return RandomNumberGenerator.GetString(Unreserved, VerifierLength);
    }

    /// <summary>
    /// The S256 challenge of the verifier: BASE64URL(SHA256(ASCII(verifier))) without padding.
    /// </summary>
    public static string ChallengeOf(string verifier)
    {
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    }
}
