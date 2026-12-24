namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Names of the authentication with personal API keys.
/// </summary>
public static class ApiKeyDefaults
{
    /// <summary>
    /// The authentication scheme of requests with an API key, also the name of its security scheme in the OpenAPI
    /// document.
    /// </summary>
    public const string AuthenticationScheme = "ApiKey";

    /// <summary>
    /// The header that carries the key.
    /// </summary>
    public const string HeaderName = "X-API-Key";

    /// <summary>
    /// The default authentication scheme: requests with the header <see cref="HeaderName"/> are authenticated by
    /// <see cref="AuthenticationScheme"/>, all others by the session token.
    /// </summary>
    public const string SelectorScheme = "SessionOrApiKey";
}
