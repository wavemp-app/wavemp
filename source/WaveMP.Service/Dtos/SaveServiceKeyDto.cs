using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The keys of an external service. Surrounding white space is removed. A missing, null or empty value keeps the stored
/// one, since stored values are never returned; to remove the keys, use DeleteServiceKey. Write-only: responses only
/// say which values are set.
/// </summary>
public sealed class SaveServiceKeyDto
{
    /// <summary>
    /// The API key (Last.fm, fanart.tv): letters (A to Z) and digits, at most <c>maxLength</c> of the field.
    /// </summary>
    [StringLength(256)]
    public string? ApiKey { get; init; }

    /// <summary>
    /// The shared secret (Last.fm): letters (A to Z) and digits, at most <c>maxLength</c> of the field.
    /// </summary>
    [StringLength(256)]
    public string? SharedSecret { get; init; }

    /// <summary>
    /// The client ID of the developer app (Spotify): letters (A to Z) and digits, at most <c>maxLength</c> of the
    /// field. The client ID of the OAuth client of Google (YouTube) has the form
    /// <c>123456789012-abc123.apps.googleusercontent.com</c>.
    /// </summary>
    [StringLength(256)]
    public string? ClientId { get; init; }

    /// <summary>
    /// The client secret of the developer app (Spotify): letters (A to Z) and digits, at most <c>maxLength</c> of the
    /// field. The client secret of Google (YouTube) may also contain hyphens and underscores.
    /// </summary>
    [StringLength(256)]
    public string? ClientSecret { get; init; }

    /// <summary>
    /// The team ID of the developer account (Apple Music): letters (A to Z) and digits.
    /// </summary>
    [StringLength(256)]
    public string? TeamId { get; init; }

    /// <summary>
    /// The ID of the MusicKit key (Apple Music): letters (A to Z) and digits.
    /// </summary>
    [StringLength(256)]
    public string? KeyId { get; init; }

    /// <summary>
    /// The private key of the MusicKit key (Apple Music): the whole content of the .p8 file, from
    /// <c>-----BEGIN PRIVATE KEY-----</c> to <c>-----END PRIVATE KEY-----</c>; whether Apple accepts it shows the test.
    /// </summary>
    [StringLength(8192)]
    public string? PrivateKey { get; init; }
}
