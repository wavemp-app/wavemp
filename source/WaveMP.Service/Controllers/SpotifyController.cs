using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Spotify.Models;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The Spotify account of the profile of the current session, with WaveMP as its remote control: connect the account,
/// see what plays, browse the playlists and the saved songs and albums, and control the playback on the devices of the
/// account (Spotify Connect). Every request goes through the official Spotify Web API with the developer app of the
/// profile (SaveMyServiceKey). The audio stays at Spotify: nothing is downloaded, cached or mixed with the own music,
/// and the library of the account is not stored. Spotify requires Premium for the commands.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/spotify")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed partial class SpotifyController(
    ISpotifyConnectionService connections,
    ISpotifyRemote remote) : ControllerBase
{
    private const string SpotifyIdPattern = "^[A-Za-z0-9]{1,64}$";

    /// <summary>
    /// The description of the Retry-After header of the 503 answers in the OpenAPI document.
    /// </summary>
    private const string SpotifyRetryAfter = "Only with code `streaming.rate_limited`: whole seconds (rounded up) "
        + "until Spotify may be asked again. Missing if Spotify names no wait.";

    /// <summary>
    /// Returns the address at Spotify on which the user allows WaveMP to control the account. Spotify sends the
    /// browser back to <paramref name="redirectUri"/> with <c>code</c> and <c>state</c>, which the client passes to
    /// ConnectSpotify. Its path is fixed: <c>/settings/streaming/spotify</c>, the callback page of the web app; only
    /// its origin, the address at which the user opened WaveMP, comes from the client. It must be registered in the
    /// developer app exactly like this; Spotify only accepts HTTPS addresses and http://127.0.0.1 addresses. The
    /// <c>state</c> of the authorization works only once, within 15 minutes and only on this server until it restarts.
    /// </summary>
    /// <param name="redirectUri">The address Spotify sends the browser back to: the origin of WaveMP and the path
    /// <c>/settings/streaming/spotify</c>, without user info, query or fragment.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The address.</response>
    /// <response code="400">The redirect address is missing, no absolute HTTP or HTTPS address, has user info, a query
    /// or a fragment, or (with a developer app) another path (code <c>request.invalid</c>).</response>
    /// <response code="409">The profile has no developer app (code <c>streaming.not_configured</c>).</response>
    [NoApiKey]
    [HttpGet("authorization", Name = "GetSpotifyAuthorization")]
    [ProducesResponseType<SpotifyAuthorizationDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SpotifyAuthorizationDto>> GetSpotifyAuthorizationAsync(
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

        StreamingResult<SpotifyAuthorization> result = await connections.CreateAuthorizationAsync(
            User.GetUserId(),
            redirectUri,
            cancellationToken);
        if (result.Status == StreamingStatus.InvalidReturnAddress)
        {
            ModelState.AddValidationError(nameof(redirectUri), ValidationErrorCodeDto.InvalidFormat);
            return ValidationProblem();
        }

        return result.IsDone
            ? Ok(new SpotifyAuthorizationDto { Url = result.Value.Url, ExpiresAt = result.Value.ExpiresAt })
            : this.StreamingProblem(result);
    }

    /// <summary>
    /// Connects the Spotify account of the current profile with the answer of Spotify to GetSpotifyAuthorization and
    /// replaces an earlier connection. The server trades the code for tokens and keeps only the refresh token,
    /// encrypted.
    /// </summary>
    /// <param name="request">The answer of Spotify.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connected account.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="409">The profile has no developer app (code <c>streaming.not_configured</c>).</response>
    /// <response code="422">The state is not one of this profile, was changed, expired or used already (code
    /// <c>streaming.authorization_invalid</c>), or Spotify did not accept the code (code
    /// <c>streaming.authorization_rejected</c>).</response>
    /// <response code="503">Spotify cannot be reached (code <c>streaming.service_unavailable</c>).</response>
    [NoApiKey]
    [HttpPut("connection", Name = "ConnectSpotify")]
    [Consumes("application/json")]
    [ProducesResponseType<SpotifyConnectionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<SpotifyConnectionDto>> ConnectSpotifyAsync(
        ConnectSpotifyDto request,
        CancellationToken cancellationToken)
    {
        SpotifyConnectResult result = await connections.ConnectAsync(
            User.GetUserId(),
            request.Code,
            request.State,
            cancellationToken);
        return result.Status switch
        {
            SpotifyConnectStatus.Connected when result.State is { } state => Ok(state.ToDto()),
            SpotifyConnectStatus.NotConfigured => this.Problem(
                ProblemCodeDto.StreamingNotConfigured,
                StatusCodes.Status409Conflict),
            SpotifyConnectStatus.InvalidState => this.Problem(
                ProblemCodeDto.StreamingAuthorizationInvalid,
                StatusCodes.Status422UnprocessableEntity),
            SpotifyConnectStatus.Rejected => this.Problem(
                ProblemCodeDto.StreamingAuthorizationRejected,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.StreamingServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }

    /// <summary>
    /// Disconnects the Spotify account of the current profile and deletes its credentials. The access of the app can
    /// additionally be removed in the account settings of Spotify.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The account is disconnected.</response>
    /// <response code="404">No account is connected (code <c>streaming.not_connected</c>).</response>
    [NoApiKey]
    [HttpDelete("connection", Name = "DisconnectSpotify")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DisconnectSpotifyAsync(CancellationToken cancellationToken)
    {
        return await connections.DisconnectAsync(User.GetUserId(), cancellationToken)
            ? NoContent()
            : this.Problem(ProblemCodeDto.StreamingNotConnected, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Tests the connection with Spotify without changing anything there: asks for the account, records its name and
    /// whether it has Premium. A connection Spotify refuses becomes <c>AuthorizationFailed</c>.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connection after the test.</response>
    /// <response code="409">No account is connected (code <c>streaming.not_connected</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("connection/tests", Name = "TestSpotifyConnection")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<SpotifyConnectionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<SpotifyConnectionDto>> TestSpotifyConnectionAsync(
        CancellationToken cancellationToken)
    {
        StreamingResult<SpotifyConnectionState> result = await connections.TestAsync(
            User.GetUserId(),
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns what plays at Spotify for the account. Without an active device <c>isActive</c> is false.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playback.</response>
    /// <response code="409">Not configured, not connected or the connection failed (codes
    /// <c>streaming.not_configured</c>, <c>streaming.not_connected</c>,
    /// <c>streaming.authorization_failed</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("player", Name = "GetSpotifyPlayer")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<SpotifyPlayerDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<SpotifyPlayerDto>> GetSpotifyPlayerAsync(CancellationToken cancellationToken)
    {
        StreamingResult<SpotifyPlayer> result = await remote.GetPlayerAsync(User.GetUserId(), cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns the devices of the account that are open now (Spotify Connect).
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The devices.</response>
    /// <response code="409">Not configured, not connected or the connection failed.</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("devices", Name = "GetSpotifyDevices")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<SpotifyDevicesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<SpotifyDevicesDto>> GetSpotifyDevicesAsync(CancellationToken cancellationToken)
    {
        StreamingResult<IReadOnlyList<SpotifyDevice>> result = await remote.GetDevicesAsync(
            User.GetUserId(),
            cancellationToken);
        return result.IsDone
            ? Ok(new SpotifyDevicesDto { Devices = [.. result.Value.Select(device => device.ToDto())] })
            : this.StreamingProblem(result);
    }

    /// <summary>
    /// Sends a command to the playback at Spotify: play (a playlist, album, artist or songs, or continue), pause,
    /// next, previous, seek, volume, or move the playback to another device.
    /// </summary>
    /// <param name="request">The command.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">Spotify took the command.</response>
    /// <response code="400">The command is invalid (code <c>request.invalid</c>; <c>required</c> for a value the
    /// command needs: <c>positionMilliseconds</c> for Seek, <c>volumePercent</c> for Volume, <c>deviceId</c> for
    /// Transfer; <c>invalid_format</c> for an item of <c>trackUris</c> that is no song URI).</response>
    /// <response code="404">The device or item does not exist (code <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not configured, not connected, the connection failed, no Premium, no active device or not
    /// allowed (codes <c>streaming.not_configured</c>, <c>streaming.not_connected</c>,
    /// <c>streaming.authorization_failed</c>, <c>streaming.premium_required</c>, <c>streaming.no_active_device</c>,
    /// <c>streaming.restricted</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [ApiKeyPermission(ApiKeyPermission.ControlPlayback)]
    [HttpPost("player/commands", Name = "SendSpotifyCommand")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> SendSpotifyCommandAsync(
        SpotifyCommandDto request,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum(request.Type, "type");
        Validate(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<StreamingDone> result = await remote.SendAsync(
            User.GetUserId(),
            request.ToCommand(),
            cancellationToken);
        return result.IsDone ? NoContent() : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns a page of the playlists of the account (own and followed).
    /// </summary>
    /// <param name="offset">Number of playlists to skip.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of playlists.</response>
    /// <response code="400">Invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed.</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("playlists", Name = "ListSpotifyPlaylists")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<PageDto<SpotifyPlaylistDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PageDto<SpotifyPlaylistDto>>> ListSpotifyPlaylistsAsync(
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<SpotifyPage<SpotifyPlaylist>> result = await remote.GetPlaylistsAsync(
            User.GetUserId(),
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto(playlist => playlist.ToDto())) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns a page of the songs of a playlist. Spotify only lists the songs of playlists the account owns or
    /// collaborates on; for others the answer is 409 with <c>streaming.restricted</c>, while the playlist itself can
    /// still be played.
    /// </summary>
    /// <param name="id">The Spotify ID of the playlist.</param>
    /// <param name="offset">Number of songs to skip.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of songs.</response>
    /// <response code="400">Invalid ID or paging (code <c>request.invalid</c>).</response>
    /// <response code="404">The playlist does not exist (code <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not configured, not connected, the connection failed, or the songs are not listed for
    /// this account (code <c>streaming.restricted</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("playlists/{id}/tracks", Name = "ListSpotifyPlaylistTracks")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<PageDto<SpotifyTrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PageDto<SpotifyTrackDto>>> ListSpotifyPlaylistTracksAsync(
        [RegularExpression(SpotifyIdPattern)] string id,
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<SpotifyPage<SpotifyTrack>> result = await remote.GetPlaylistTracksAsync(
            User.GetUserId(),
            id,
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto(track => track.ToDto())) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns a page of the saved songs of the account ("Liked Songs").
    /// </summary>
    /// <param name="offset">Number of songs to skip.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of songs.</response>
    /// <response code="400">Invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed.</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("tracks", Name = "ListSpotifySavedTracks")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<PageDto<SpotifyTrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PageDto<SpotifyTrackDto>>> ListSpotifySavedTracksAsync(
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<SpotifyPage<SpotifyTrack>> result = await remote.GetSavedTracksAsync(
            User.GetUserId(),
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto(track => track.ToDto())) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns a page of the saved albums of the account.
    /// </summary>
    /// <param name="offset">Number of albums to skip.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of albums.</response>
    /// <response code="400">Invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed.</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("albums", Name = "ListSpotifySavedAlbums")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<PageDto<SpotifyAlbumDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PageDto<SpotifyAlbumDto>>> ListSpotifySavedAlbumsAsync(
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<SpotifyPage<SpotifyAlbum>> result = await remote.GetSavedAlbumsAsync(
            User.GetUserId(),
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto(album => album.ToDto())) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Returns a page of the songs of an album; each carries the artwork of the album.
    /// </summary>
    /// <param name="id">The Spotify ID of the album.</param>
    /// <param name="offset">Number of songs to skip.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of songs.</response>
    /// <response code="400">Invalid ID or paging (code <c>request.invalid</c>).</response>
    /// <response code="404">The album does not exist (code <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed.</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("albums/{id}/tracks", Name = "ListSpotifyAlbumTracks")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, SpotifyRetryAfter)]
    [ProducesResponseType<PageDto<SpotifyTrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PageDto<SpotifyTrackDto>>> ListSpotifyAlbumTracksAsync(
        [RegularExpression(SpotifyIdPattern)] string id,
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<SpotifyPage<SpotifyTrack>> result = await remote.GetAlbumTracksAsync(
            User.GetUserId(),
            id,
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto(track => track.ToDto())) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Checks the values each command needs; the formats are checked by the attributes of the DTO.
    /// </summary>
    private void Validate(SpotifyCommandDto request)
    {
        switch (request.Type)
        {
            case SpotifyCommandTypeDto.Seek when request.PositionMilliseconds is null:
                ModelState.AddValidationError("positionMilliseconds", ValidationErrorCodeDto.Required);
                break;
            case SpotifyCommandTypeDto.Volume when request.VolumePercent is null:
                ModelState.AddValidationError("volumePercent", ValidationErrorCodeDto.Required);
                break;
            case SpotifyCommandTypeDto.Transfer when request.DeviceId is null:
                ModelState.AddValidationError("deviceId", ValidationErrorCodeDto.Required);
                break;
            default:
                break;
        }

        if (request.TrackUris is { } uris && uris.Any(uri => uri is null || !TrackUri().IsMatch(uri)))
        {
            ModelState.AddValidationError("trackUris", ValidationErrorCodeDto.InvalidFormat);
        }
    }

    private static bool IsRedirectUri(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !value.Contains('#', StringComparison.Ordinal)
            && !value.Contains('?', StringComparison.Ordinal)
            && string.IsNullOrEmpty(uri.UserInfo);
    }

    [GeneratedRegex(SpotifyCommandDto.TrackUriPattern, RegexOptions.CultureInvariant)]
    private static partial Regex TrackUri();
}
