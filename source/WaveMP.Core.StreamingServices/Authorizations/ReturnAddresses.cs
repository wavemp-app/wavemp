namespace WaveMP.Core.StreamingServices.Authorizations;

/// <summary>
/// The return address (redirect URI) of a sign-in at a service, where the service sends the browser back with its
/// answer. Its path is fixed on the server, the callback page of the web app for the service; only the origin (scheme
/// <c>http</c> or <c>https</c>, host and port) comes from the address the client sends, the one at which the user
/// opened WaveMP.
/// </summary>
public static class ReturnAddresses
{
    /// <summary>
    /// The return address of the origin of <paramref name="value"/> with <paramref name="path"/>, or <c>null</c> if the
    /// value is no absolute HTTP or HTTPS address with exactly this path, or has user info, a query or a fragment.
    /// </summary>
    public static string? Of(string? value, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (string.IsNullOrEmpty(value)
            || value.Contains('?', StringComparison.Ordinal)
            || value.Contains('#', StringComparison.Ordinal)
            || !Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || uri.UserInfo.Length > 0
            || uri.Host.Length == 0
            || !string.Equals(uri.AbsolutePath, path, StringComparison.Ordinal))
        {
            return null;
        }

        return uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped) + path;
    }
}
