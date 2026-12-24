namespace WaveMP.Service.Dtos;

/// <summary>
/// A new personal API key. The key is shown this once; the server keeps only its hash and never returns it again.
/// </summary>
public sealed class CreatedApiKeyDto
{
    /// <summary>
    /// The key itself. External tools send it in the header X-API-Key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// The created key as it is listed.
    /// </summary>
    public required ApiKeyDto ApiKey { get; init; }
}
