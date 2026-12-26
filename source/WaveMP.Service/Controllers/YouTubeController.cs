using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The Google account of the profile of the current session, for the import of the playlists of YouTube Music (which
/// are YouTube playlists): connect the account with the OAuth 2.0 flow of Google, test and disconnect it. The server
/// uses its own OAuth client (service YouTube in the settings of services, entered by an admin) and asks only for
/// read access (<c>youtube.readonly</c>). The import itself is ListYouTubeImportPlaylists and
/// PreviewYouTubePlaylistImport. Only metadata is read through the official YouTube Data API; no audio or video is
/// downloaded, and WaveMP does not play YouTube.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/youtube")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class YouTubeController(IYouTubeConnectionService connections) : ControllerBase
{
    private const string YouTubeRetryAfter = "Only with code `streaming.rate_limited`: whole seconds (rounded up) "
        + "until YouTube may be asked again. Missing if YouTube names no wait (e.g. when the daily quota of the "
        + "project is used up).";

    /// <summary>
    /// Returns the YouTube connection of the current profile: whether the server has an OAuth client of Google and
    /// whether the profile connected its account.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connection.</response>
    [HttpGet("connection", Name = "GetYouTubeConnection")]
    [ProducesResponseType<YouTubeConnectionDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<YouTubeConnectionDto>> GetYouTubeConnectionAsync(
        CancellationToken cancellationToken)
    {
        return Ok((await connections.GetStateAsync(User.GetUserId(), cancellationToken)).ToDto());
    }

    /// <summary>
    /// Returns the address at Google on which the user allows WaveMP to read the YouTube account. Google sends the
    /// browser back to <paramref name="redirectUri"/> with <c>code</c> and <c>state</c>, which the client passes to
    /// ConnectYouTube. Its path is fixed: <c>/settings/streaming/youtube</c>, the callback page of the web app; only
    /// its origin, the address at which the user opened WaveMP, comes from the client. It must be an authorized
    /// redirect URI of the OAuth client exactly like this; Google only accepts HTTPS addresses with a domain name, and
    /// HTTP only for <c>localhost</c>. The authorization uses PKCE (S256), and its <c>state</c> works only once, within
    /// 15 minutes and only on this server until it restarts.
    /// </summary>
    /// <param name="redirectUri">The address Google sends the browser back to: the origin of WaveMP and the path
    /// <c>/settings/streaming/youtube</c>, without user info, query or fragment.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The address.</response>
    /// <response code="400">The redirect address is missing, no absolute HTTP or HTTPS address, has user info, a query
    /// or a fragment, or (with an OAuth client) another path (code <c>request.invalid</c>).</response>
    /// <response code="409">The server has no OAuth client of Google (code <c>streaming.not_configured</c>).</response>
    [NoApiKey]
    [HttpGet("authorization", Name = "GetYouTubeAuthorization")]
    [ProducesResponseType<YouTubeAuthorizationDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<YouTubeAuthorizationDto>> GetYouTubeAuthorizationAsync(
        [FromQuery, Required, StringLength(512)] string redirectUri,
        CancellationToken cancellationToken)
    {
        if (ModelState.IsValid && !IsRedirectUri(redirectUri))
        {
            ModelState.AddValidationError(nameof(redirectUri), ValidationErrorCodeDto.InvalidFormat);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<YouTubeAuthorization> result = await connections.CreateAuthorizationAsync(
            User.GetUserId(),
            redirectUri,
            cancellationToken);
        if (result.Status == StreamingStatus.InvalidReturnAddress)
        {
            ModelState.AddValidationError(nameof(redirectUri), ValidationErrorCodeDto.InvalidFormat);
            return ValidationProblem();
        }

        return result.IsDone
            ? Ok(new YouTubeAuthorizationDto { Url = result.Value.Url, ExpiresAt = result.Value.ExpiresAt })
            : this.StreamingProblem(result);
    }

    /// <summary>
    /// Connects the Google account of the current profile with the answer of Google to GetYouTubeAuthorization and
    /// replaces an earlier connection. The server trades the code for tokens and keeps only the refresh token,
    /// encrypted.
    /// </summary>
    /// <param name="request">The answer of Google.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connected account.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="409">The server has no OAuth client of Google (code <c>streaming.not_configured</c>).</response>
    /// <response code="422">The state is not one of this profile, was changed, expired or used already (code
    /// <c>streaming.authorization_invalid</c>), or Google did not accept the code or the read access was not allowed
    /// (code <c>streaming.authorization_rejected</c>).</response>
    /// <response code="503">Google cannot be reached (code <c>streaming.service_unavailable</c>).</response>
    [NoApiKey]
    [HttpPut("connection", Name = "ConnectYouTube")]
    [Consumes("application/json")]
    [ProducesResponseType<YouTubeConnectionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<YouTubeConnectionDto>> ConnectYouTubeAsync(
        ConnectYouTubeDto request,
        CancellationToken cancellationToken)
    {
        YouTubeConnectResult result = await connections.ConnectAsync(
            User.GetUserId(),
            request.Code,
            request.State,
            cancellationToken);
        return result.Status switch
        {
            YouTubeConnectStatus.Connected when result.State is { } state => Ok(state.ToDto()),
            YouTubeConnectStatus.NotConfigured => this.Problem(
                ProblemCodeDto.StreamingNotConfigured,
                StatusCodes.Status409Conflict),
            YouTubeConnectStatus.InvalidState => this.Problem(
                ProblemCodeDto.StreamingAuthorizationInvalid,
                StatusCodes.Status422UnprocessableEntity),
            YouTubeConnectStatus.Rejected => this.Problem(
                ProblemCodeDto.StreamingAuthorizationRejected,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.StreamingServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }

    /// <summary>
    /// Disconnects the Google account of the current profile, deletes its credentials and revokes the access of
    /// WaveMP at Google. Playlists imported before stay.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The account is disconnected.</response>
    /// <response code="404">No account is connected (code <c>streaming.not_connected</c>).</response>
    [NoApiKey]
    [HttpDelete("connection", Name = "DisconnectYouTube")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DisconnectYouTubeAsync(CancellationToken cancellationToken)
    {
        return await connections.DisconnectAsync(User.GetUserId(), cancellationToken)
            ? NoContent()
            : this.Problem(ProblemCodeDto.StreamingNotConnected, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Tests the connection with YouTube without changing anything there: asks for the channel of the account and
    /// records its name. A connection Google refuses becomes <c>AuthorizationFailed</c>.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connection after the test.</response>
    /// <response code="409">No account is connected, or the YouTube Data API is not enabled in the project of the
    /// OAuth client (codes <c>streaming.not_connected</c>, <c>streaming.not_configured</c>).</response>
    /// <response code="503">YouTube cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("connection/tests", Name = "TestYouTubeConnection")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, YouTubeRetryAfter)]
    [ProducesResponseType<YouTubeConnectionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<YouTubeConnectionDto>> TestYouTubeConnectionAsync(
        CancellationToken cancellationToken)
    {
        StreamingResult<YouTubeConnectionState> result = await connections.TestAsync(
            User.GetUserId(),
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    private static bool IsRedirectUri(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !value.Contains('#', StringComparison.Ordinal)
            && !value.Contains('?', StringComparison.Ordinal)
            && string.IsNullOrEmpty(uri.UserInfo);
    }
}
