using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.RateLimits;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The self-hosted media servers of the profile of the current session, for the import of their playlists: Plex
/// (server address and token), Jellyfin and Emby (server address, API key and user), and Navidrome or other servers
/// with the Subsonic or OpenSubsonic API (server address, user name and password). At most one server per kind. The
/// address and the credentials are stored only encrypted and never returned; WaveMP only reads the playlists of the
/// account through the official API of the server, changes nothing there and reads no audio. The server lists the
/// playlists (ListMediaServerImportPlaylists) and reads the songs of the chosen ones (PreviewMediaServerPlaylistImport)
/// for the same preview as a file, finding the songs of the library by the path of their file first, then by their
/// tags; the client imports the playlists the user picked with ImportMyPlaylists, with their source, so a later import
/// updates them. ImportMediaServerStatistics optionally takes over the ratings and plays of their songs.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/media-servers")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed partial class MediaServersController(
    IMediaServerConnectionService connections,
    IMediaServerPlaylistImportService imports) : ControllerBase
{
    private const int MaxPlaylists = 500;

    private const string RetryAfterDescription = "Only with code `streaming.rate_limited`: whole seconds (rounded up) "
        + "until the media server may be asked again. Missing if the server names no wait.";

    private const string TooManyRequestsDescription = "Whole seconds (rounded up) until the profile may connect or "
        + "test a media server again.";

    /// <summary>
    /// Returns the connection of the current profile to every kind of media server.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The kinds of servers in a fixed order with their connections.</response>
    [HttpGet(Name = "ListMyMediaServers")]
    [ProducesResponseType<MediaServersDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<MediaServersDto>> ListMyMediaServersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<MediaServerConnectionState> states = await connections.GetStatesAsync(
            User.GetUserId(),
            cancellationToken);
        return Ok(new MediaServersDto { Servers = [.. states.Select(state => state.ToDto())] });
    }

    /// <summary>
    /// Connects a media server to the current profile, or replaces its connection of the same kind. The WaveMP server
    /// signs in at the media server with what the user entered (Plex: the token; Jellyfin and Emby: an API key and the
    /// user whose playlists are read; Subsonic: user name and password) and stores the address and the credentials
    /// encrypted; a Subsonic password is not stored, only a token of it with a random salt. Every request to the media
    /// server checks the addresses its name resolves to (see the address of ConnectMediaServerDto); no proxy is used
    /// and redirects of the media server are not followed. Personal API keys cannot connect servers.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="request">Address and credentials.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connected server.</response>
    /// <response code="400">The request is invalid, e.g. an unknown kind, an address that is no HTTP or HTTPS address
    /// or names the server itself, or a missing user name for Jellyfin, Emby or Subsonic (code
    /// <c>request.invalid</c>).</response>
    /// <response code="403">The request uses a personal API key (code <c>auth.forbidden</c>).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="422">The server refused the credentials, has no user of this name or does not support the
    /// sign-in with a token (codes <c>streaming.credentials_rejected</c>, <c>streaming.user_not_found</c>,
    /// <c>streaming.sign_in_unsupported</c>).</response>
    /// <response code="503">The server cannot be reached at the address or is no server of this kind (code
    /// <c>streaming.server_unreachable</c>).</response>
    /// <response code="429">The profile connected or tested media servers more than 10 times within a minute (code
    /// <c>request.too_many_requests</c>).</response>
    [NoApiKey]
    [HttpPut("{kind}", Name = "ConnectMyMediaServer")]
    [EnableRateLimiting(RateLimitPolicies.MediaServerConnections)]
    [RetryAfterHeader(StatusCodes.Status429TooManyRequests, TooManyRequestsDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<MediaServerDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<MediaServerDto>> ConnectMyMediaServerAsync(
        MediaServerKindDto kind,
        ConnectMediaServerDto request,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        if (ModelState.IsValid)
        {
            if (MediaServerAddresses.Parse(request.Address) is null)
            {
                ModelState.AddValidationError("address", ValidationErrorCodeDto.InvalidFormat);
            }

            if (kind != MediaServerKindDto.Plex && string.IsNullOrWhiteSpace(request.UserName))
            {
                ModelState.AddValidationError("userName", ValidationErrorCodeDto.Required);
            }

            if (string.IsNullOrWhiteSpace(request.Secret))
            {
                ModelState.AddValidationError("secret", ValidationErrorCodeDto.Required);
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        MediaServerConnectResult result = await connections.ConnectAsync(
            User.GetUserId(),
            kind.ToEntity(),
            new MediaServerLogin(request.Address, request.UserName, request.Secret),
            cancellationToken);
        switch (result.Status)
        {
            case MediaServerConnectStatus.Connected when result.State is { } state:
                return Ok(state.ToDto());
            case MediaServerConnectStatus.InvalidAddress:
                ModelState.AddValidationError("address", ValidationErrorCodeDto.InvalidFormat);
                return ValidationProblem();
            case MediaServerConnectStatus.Rejected:
                return this.Problem(
                    ProblemCodeDto.StreamingCredentialsRejected,
                    StatusCodes.Status422UnprocessableEntity);
            case MediaServerConnectStatus.UserNotFound:
                return this.Problem(ProblemCodeDto.StreamingUserNotFound, StatusCodes.Status422UnprocessableEntity);
            case MediaServerConnectStatus.Unsupported:
                return this.Problem(
                    ProblemCodeDto.StreamingSignInUnsupported,
                    StatusCodes.Status422UnprocessableEntity);
            default:
                return this.Problem(ProblemCodeDto.StreamingServerUnreachable, StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Asks the media server whether it still accepts the connection of the current profile. A refused connection
    /// (or another server at the address) becomes <c>AuthorizationFailed</c>; an accepted one works again and takes
    /// over the names the server reports now.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The connection after the test.</response>
    /// <response code="400">An unknown kind (code <c>request.invalid</c>).</response>
    /// <response code="404">No server of this kind is connected (code <c>streaming.not_connected</c>).</response>
    /// <response code="503">The server cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    /// <response code="429">The profile connected or tested media servers more than 10 times within a minute (code
    /// <c>request.too_many_requests</c>).</response>
    [HttpPost("{kind}/tests", Name = "TestMyMediaServer")]
    [EnableRateLimiting(RateLimitPolicies.MediaServerConnections)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [RetryAfterHeader(StatusCodes.Status429TooManyRequests, TooManyRequestsDescription)]
    [ProducesResponseType<MediaServerDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<MediaServerDto>> TestMyMediaServerAsync(
        MediaServerKindDto kind,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<MediaServerConnectionState> result = await connections.TestAsync(
            User.GetUserId(),
            kind.ToEntity(),
            cancellationToken);
        if (result.Status == StreamingStatus.NotConnected)
        {
            return this.Problem(ProblemCodeDto.StreamingNotConnected, StatusCodes.Status404NotFound);
        }

        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Disconnects the media server of this kind from the current profile and deletes its stored address and
    /// credentials. Imported playlists stay; a Plex token or a Jellyfin or Emby key can additionally be removed on the
    /// server.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The server is disconnected.</response>
    /// <response code="400">An unknown kind (code <c>request.invalid</c>).</response>
    /// <response code="404">No server of this kind is connected (code <c>streaming.not_connected</c>).</response>
    [NoApiKey]
    [HttpDelete("{kind}", Name = "DisconnectMyMediaServer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DisconnectMyMediaServerAsync(
        MediaServerKindDto kind,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        return await connections.DisconnectAsync(User.GetUserId(), kind.ToEntity(), cancellationToken)
            ? NoContent()
            : this.Problem(ProblemCodeDto.StreamingNotConnected, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Returns a page of the playlists of songs of the connected media server that can be imported, as the account sees
    /// them. A playlist an earlier import of it created names that playlist.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="offset">Number of playlists to skip; the offset of the next page is in the answer.</param>
    /// <param name="limit">Size of the page, at most 100.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of playlists.</response>
    /// <response code="400">An unknown kind or invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">No server of this kind is connected, or the server refused the connection (codes
    /// <c>streaming.not_connected</c>, <c>streaming.authorization_failed</c>).</response>
    /// <response code="503">The server cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("{kind}/import-playlists", Name = "ListMediaServerImportPlaylists")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [ProducesResponseType<ServicePlaylistPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<ServicePlaylistPageDto>> ListMediaServerImportPlaylistsAsync(
        MediaServerKindDto kind,
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, IMediaServerPlaylistImportService.MaxPageSize)]
        int limit = IMediaServerPlaylistImportService.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<ServicePlaylistPage> result = await imports.ListAsync(
            User.GetUserId(),
            kind.ToEntity(),
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Reads the songs of playlists of the connected media server and tells for each song whether the library has it,
    /// like PreviewMyPlaylistImport for a file: by the path of its file on the media server first (the end of the path
    /// with folder and file name), then by title, artist, album and duration. Videos and other items that are no songs
    /// are left out. Also counts the ratings and plays of their songs that ImportMediaServerStatistics would take over
    /// (statistics). Nothing is stored; a playlist an earlier import created is named with its name of now
    /// (ExistingPlaylistId), and the import updates it.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="request">The playlists.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists with their songs and the statistics.</response>
    /// <response code="400">An unknown kind, or an id is no id of a playlist (code <c>request.invalid</c>).</response>
    /// <response code="404">A playlist does not exist or is no playlist of songs (code
    /// <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not connected, the connection failed, or the account may not read a playlist (codes
    /// <c>streaming.not_connected</c>, <c>streaming.authorization_failed</c>, <c>streaming.restricted</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The playlists have no song (code <c>playlist.import_empty</c>).</response>
    /// <response code="503">The server cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("{kind}/playlist-import-previews", Name = "PreviewMediaServerPlaylistImport")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewMediaServerPlaylistImportAsync(
        MediaServerKindDto kind,
        PreviewServicePlaylistsDto request,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        ValidateIds(request.PlaylistIds);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<MediaServerImportPreview> result = await imports.PreviewAsync(
            User.GetUserId(),
            kind.ToEntity(),
            request.PlaylistIds,
            cancellationToken);
        if (!result.IsDone)
        {
            return this.StreamingProblem(result);
        }

        return result.Value.Preview.Status switch
        {
            PlaylistFileStatus.Ok => Ok(result.Value.ToDto()),
            PlaylistFileStatus.TooLarge => this.Problem(
                ProblemCodeDto.PlaylistImportTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            _ => this.Problem(ProblemCodeDto.PlaylistImportEmpty, StatusCodes.Status422UnprocessableEntity),
        };
    }

    /// <summary>
    /// Takes over the ratings and plays the media server counts for the songs of playlists, for the songs the library
    /// has (found as in PreviewMediaServerPlaylistImport): a rating only for a song the current profile has not rated
    /// (Plex rates in half stars, rounded to whole stars), the plays so the profile has as many imported plays of a
    /// song as the server counts, never fewer than before, all at the time of the last play. Imported plays count in
    /// the statistics and are never scrobbled. Usually called after ImportMyPlaylists with the same playlists.
    /// </summary>
    /// <param name="kind">The kind of server.</param>
    /// <param name="request">The playlists and what to take over.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What was taken over.</response>
    /// <response code="400">An unknown kind, or an id is no id of a playlist (code <c>request.invalid</c>).</response>
    /// <response code="404">A playlist does not exist (code <c>streaming.item_not_found</c>), or the profile was
    /// deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="409">Not connected, the connection failed, or the account may not read a playlist (codes
    /// <c>streaming.not_connected</c>, <c>streaming.authorization_failed</c>, <c>streaming.restricted</c>).</response>
    /// <response code="413">More playlists, songs or plays than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="503">The server cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("{kind}/statistics-imports", Name = "ImportMediaServerStatistics")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<MediaServerStatisticsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<MediaServerStatisticsDto>> ImportMediaServerStatisticsAsync(
        MediaServerKindDto kind,
        ImportMediaServerStatisticsDto request,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<MediaServerKindDto>(kind, nameof(kind));
        ValidateIds(request.PlaylistIds);
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<MediaServerStatisticsResult> result = await imports.ImportStatisticsAsync(
            User.GetUserId(),
            kind.ToEntity(),
            request.PlaylistIds,
            new MediaServerStatisticsParts(request.Ratings, request.PlayCounts),
            cancellationToken);
        if (!result.IsDone)
        {
            return this.StreamingProblem(result);
        }

        return result.Value is { Status: PlaylistFileStatus.Ok, Statistics: { } statistics }
            ? Ok(statistics.ToDto())
            : this.Problem(ProblemCodeDto.PlaylistImportTooLarge, StatusCodes.Status413PayloadTooLarge);
    }

    private void ValidateIds(IReadOnlyList<string>? ids)
    {
        if (ids is { Count: > MaxPlaylists })
        {
            // Also refused by the limit of the request; checked here so the ids are never used unchecked.
            ModelState.AddValidationError("playlistIds", ValidationErrorCodeDto.MaxItems, max: MaxPlaylists);
            return;
        }

        if (ids?.Any(id => id is null || !PlaylistId().IsMatch(id)) == true)
        {
            ModelState.AddValidationError("playlistIds", ValidationErrorCodeDto.InvalidFormat);
        }
    }

    /// <summary>
    /// The id of a playlist at a media server: letters, digits, dots, hyphens and underscores (Plex: a number,
    /// Jellyfin and Emby: hexadecimal, Subsonic: a number or a text id), but not only dots: <c>.</c> and <c>..</c>
    /// would name another path of the server.
    /// </summary>
    [GeneratedRegex(@"^(?!\.+$)[A-Za-z0-9._-]{1,128}$")]
    private static partial Regex PlaylistId();
}
