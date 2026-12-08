namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// The MusicKit key of the server at Apple. Secret: <see cref="ToString"/> never shows the private key.
/// </summary>
/// <param name="TeamId">The team ID of the developer account.</param>
/// <param name="KeyId">The ID of the key.</param>
/// <param name="PrivateKey">The private key in PEM format, the content of the .p8 file.</param>
public sealed record AppleMusicKey(string TeamId, string KeyId, string PrivateKey)
{
    public override string ToString()
    {
        return $"{nameof(AppleMusicKey)} ({TeamId}, {KeyId}; private key hidden)";
    }
}
