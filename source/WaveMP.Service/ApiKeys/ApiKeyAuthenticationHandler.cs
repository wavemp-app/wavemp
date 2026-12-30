using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Authenticates requests with a personal API key in the header <see cref="ApiKeyDefaults.HeaderName"/>: the profile
/// of the key, with its session (the id of the key) so media URLs and tickets of the real-time connection can be
/// issued to it, and the role and permissions limited by the key (see <see cref="ProfileAccess"/>). Like the session
/// token, everything comes from the database on every request, so revoking the key or changing the profile applies at
/// once. Requests without the header are left to the other schemes; a header with more than one value or an unknown
/// key fails and counts for the limit of wrong keys of the client (see <see cref="ApiKeyFailureLimiter"/>).
/// </summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IApiKeyService apiKeys,
    ApiKeyFailureLimiter failures) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>
    /// The key a request presents in the header: its single value without surrounding spaces, or <c>null</c> if the
    /// header has no value or more than one.
    /// </summary>
    internal static string? PresentedKey(StringValues values)
    {
        return values is [{ Length: > 0 } key] ? key.Trim() : null;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyDefaults.HeaderName, out StringValues values))
        {
            return AuthenticateResult.NoResult();
        }

        if (PresentedKey(values) is not { } key)
        {
            failures.RecordFailure(Context.Connection.RemoteIpAddress);
            return AuthenticateResult.Fail("The API key header must have exactly one value.");
        }

        CancellationToken requestAborted = Context.RequestAborted;
        ApiKeyIdentity? found;
        try
        {
            found = await apiKeys.AuthenticateAsync(key, requestAborted);
        }
        catch (OperationCanceledException) when (requestAborted.IsCancellationRequested)
        {
            // Like the session token: a request the client aborts is not authenticated, without an error in the log.
            return AuthenticateResult.Fail("The request was aborted.");
        }

        if (found is null)
        {
            failures.RecordFailure(Context.Connection.RemoteIpAddress, key);
            return AuthenticateResult.Fail("The API key is not valid.");
        }

        failures.RecordSuccess(key);

        string keyId = found.KeyId.ToString("D", CultureInfo.InvariantCulture);
        ClaimsIdentity identity = new(
            [
                new Claim(WaveMpClaimTypes.Subject, found.User.Id.ToString("D", CultureInfo.InvariantCulture)),
                new Claim(WaveMpClaimTypes.SessionId, keyId),
            ],
            Scheme.Name,
            WaveMpClaimTypes.Subject,
            WaveMpClaimTypes.Role);
        AccessClaims.Apply(identity, found.Access, found.KeyId);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
