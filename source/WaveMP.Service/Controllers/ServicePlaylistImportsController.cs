using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.RateLimits;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Imports the playlists of the streaming services of the current profile: Spotify through its connected account
/// (with the saved songs), Apple Music through the sign-in of the user in the browser (MusicKit) with the MusicKit key
/// of the server, YouTube Music through the connected Google account of the profile (ConnectYouTube) with the OAuth
/// client of the server (with the liked music). The server lists the playlists of the account and reads the songs of
/// the chosen ones (title, artists, album, duration, ISRC if the service names it) for the same preview as a file;
/// the client imports the playlists the user picked with ImportMyPlaylists, with their source, so a later import of
/// the same playlist updates the playlist instead of creating a second one. Only metadata is read through the
/// official APIs; no audio or video is downloaded or cached. With a personal API key, listing and previewing the
/// playlists needs the permission ManageCollection: the playlists come from another account of the user.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed partial class ServicePlaylistImportsController(IServicePlaylistImportService imports) : ControllerBase
{
    /// <summary>
    /// The header with the Music User Token of the user, as the Apple Music API names it.
    /// </summary>
    public const string MusicUserTokenHeader = "Music-User-Token";

    private const int MaxPlaylists = 500;

    /// <summary>
    /// A page token of the YouTube Data API: letters, digits, hyphens and underscores.
    /// </summary>
    private const string PageTokenPattern = "^[A-Za-z0-9_-]+$";

    private const string RetryAfterDescription = "Only with code `streaming.rate_limited`: whole seconds (rounded up) "
        + "until the service may be asked again. Missing if the service names no wait.";

    /// <summary>
    /// Returns a page of the playlists of the Spotify account of the current profile that can be imported; the first
    /// page starts with the saved songs (kind LikedSongs, id <c>liked-songs</c>). A playlist an earlier import of it
    /// created names that playlist.
    /// </summary>
    /// <param name="offset">Number of playlists to skip; the offset of the next page is in the answer.</param>
    /// <param name="limit">Size of the page, at most 50.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of playlists.</response>
    /// <response code="400">Invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed (codes
    /// <c>streaming.not_configured</c>, <c>streaming.not_connected</c>,
    /// <c>streaming.authorization_failed</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("spotify/import-playlists", Name = "ListSpotifyImportPlaylists")]
    [ApiKeyPermission(ApiKeyPermission.ManageCollection)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [ProducesResponseType<ServicePlaylistPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<ServicePlaylistPageDto>> ListSpotifyImportPlaylistsAsync(
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, ISpotifyRemote.MaxPageSize)] int limit = ISpotifyRemote.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<ServicePlaylistPage> result = await imports.ListSpotifyAsync(
            User.GetUserId(),
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Reads the songs of playlists of the Spotify account (or of its saved songs, id <c>liked-songs</c>) and tells
    /// for each song whether the library has it, like PreviewMyPlaylistImport for a file. Nothing is stored. A playlist
    /// an earlier import created is named with its name of now (ExistingPlaylistId); the import updates it.
    /// </summary>
    /// <param name="request">The playlists.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists with their songs.</response>
    /// <response code="400">An id is no Spotify ID (code <c>request.invalid</c>).</response>
    /// <response code="404">A playlist does not exist (code <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not configured, not connected, the connection failed, or Spotify does not list the songs
    /// of a playlist for this account (code <c>streaming.restricted</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The playlists have no song (code <c>playlist.import_empty</c>).</response>
    /// <response code="429">Another preview of the profile is still running (code
    /// <c>request.too_many_requests</c>).</response>
    /// <response code="503">Spotify cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("spotify/playlist-import-previews", Name = "PreviewSpotifyPlaylistImport")]
    [EnableRateLimiting(RateLimitPolicies.ServicePlaylistPreviews)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewSpotifyPlaylistImportAsync(
        PreviewServicePlaylistsDto request,
        CancellationToken cancellationToken)
    {
        ValidateIds(request, id => id == IServicePlaylistImportService.LikedSongsId || SpotifyId().IsMatch(id));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<PlaylistImportPreview> result = await imports.PreviewSpotifyAsync(
            User.GetUserId(),
            request.PlaylistIds,
            cancellationToken);
        return Preview(result);
    }

    /// <summary>
    /// Returns a page of the playlists of the library of the user at Apple Music that can be imported. The client
    /// signs the user in through MusicKit on the web (with GetAppleMusicDeveloperToken) and passes the Music User
    /// Token in the header Music-User-Token; the server neither stores nor logs it.
    /// </summary>
    /// <param name="musicUserToken">The Music User Token of the user.</param>
    /// <param name="offset">Number of playlists to skip; the offset of the next page is in the answer.</param>
    /// <param name="limit">Size of the page, at most 100.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of playlists.</response>
    /// <response code="400">The token is missing or the paging is invalid (code <c>request.invalid</c>).</response>
    /// <response code="409">The server has no usable MusicKit key (code <c>streaming.not_configured</c>) or Apple
    /// refused the token of the user (code <c>streaming.authorization_failed</c>); the user signs in again.</response>
    /// <response code="503">Apple Music cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("apple-music/import-playlists", Name = "ListAppleMusicImportPlaylists")]
    [ApiKeyPermission(ApiKeyPermission.ManageCollection)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [ProducesResponseType<ServicePlaylistPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<ServicePlaylistPageDto>> ListAppleMusicImportPlaylistsAsync(
        [FromHeader(Name = MusicUserTokenHeader), Required, StringLength(4096)] string musicUserToken,
        [FromQuery, Range(0, 100_000)] int offset = 0,
        [FromQuery, Range(1, IAppleMusicLibrary.MaxPageSize)] int limit = IAppleMusicLibrary.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<ServicePlaylistPage> result = await imports.ListAppleMusicAsync(
            User.GetUserId(),
            musicUserToken,
            offset,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Reads the songs of playlists of the library of the user at Apple Music and tells for each song whether the
    /// library of WaveMP has it, like PreviewMyPlaylistImport for a file. Nothing is stored. The Music User Token is
    /// passed in the header Music-User-Token, as for ListAppleMusicImportPlaylists.
    /// </summary>
    /// <param name="musicUserToken">The Music User Token of the user.</param>
    /// <param name="request">The playlists.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists with their songs.</response>
    /// <response code="400">The token is missing or an id is no library ID (code <c>request.invalid</c>).</response>
    /// <response code="404">A playlist does not exist (code <c>streaming.item_not_found</c>).</response>
    /// <response code="409">No usable MusicKit key, or Apple refused the token of the user (codes
    /// <c>streaming.not_configured</c>, <c>streaming.authorization_failed</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The playlists have no song (code <c>playlist.import_empty</c>).</response>
    /// <response code="429">Another preview of the profile is still running (code
    /// <c>request.too_many_requests</c>).</response>
    /// <response code="503">Apple Music cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("apple-music/playlist-import-previews", Name = "PreviewAppleMusicPlaylistImport")]
    [EnableRateLimiting(RateLimitPolicies.ServicePlaylistPreviews)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewAppleMusicPlaylistImportAsync(
        [FromHeader(Name = MusicUserTokenHeader), Required, StringLength(4096)] string musicUserToken,
        PreviewServicePlaylistsDto request,
        CancellationToken cancellationToken)
    {
        ValidateIds(request, id => AppleMusicId().IsMatch(id));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<PlaylistImportPreview> result = await imports.PreviewAppleMusicAsync(
            User.GetUserId(),
            musicUserToken,
            request.PlaylistIds,
            cancellationToken);
        return Preview(result);
    }

    /// <summary>
    /// Returns a page of the playlists of the YouTube account of the current profile that can be imported; those of
    /// YouTube Music are YouTube playlists. The first page starts with the liked music (kind LikedSongs, id
    /// <c>liked-songs</c>). A playlist an earlier import of it created names that playlist. Each page costs the
    /// Google Cloud project of the server 1 or 2 units of its daily quota.
    /// </summary>
    /// <param name="pageToken">The token of the page, nextPageToken of the previous page; missing for the
    /// first.</param>
    /// <param name="limit">Size of the page, at most 50 (the liked music comes on top).</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of playlists.</response>
    /// <response code="400">Invalid paging (code <c>request.invalid</c>).</response>
    /// <response code="409">Not configured, not connected or the connection failed (codes
    /// <c>streaming.not_configured</c>, <c>streaming.not_connected</c>,
    /// <c>streaming.authorization_failed</c>).</response>
    /// <response code="503">YouTube cannot be reached or limits the requests, e.g. the daily quota of the project is
    /// used up (codes <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpGet("youtube/import-playlists", Name = "ListYouTubeImportPlaylists")]
    [ApiKeyPermission(ApiKeyPermission.ManageCollection)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [ProducesResponseType<ServicePlaylistPageDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<ServicePlaylistPageDto>> ListYouTubeImportPlaylistsAsync(
        [FromQuery, StringLength(256), RegularExpression(PageTokenPattern)] string? pageToken = null,
        [FromQuery, Range(1, IYouTubeLibrary.MaxPageSize)] int limit = IYouTubeLibrary.MaxPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<ServicePlaylistPage> result = await imports.ListYouTubeAsync(
            User.GetUserId(),
            pageToken,
            limit,
            cancellationToken);
        return result.IsDone ? Ok(result.Value.ToDto()) : this.StreamingProblem(result);
    }

    /// <summary>
    /// Reads the videos of playlists of the YouTube account (or of its liked music, id <c>liked-songs</c>, which
    /// holds the liked videos of the category Music) and derives a song from each: from the description YouTube
    /// Music writes for its songs (title, artists, album), from the channel "Artist - Topic", from a title "Artist -
    /// Title", or from the title and the channel; additions such as "(Official Video)" are removed. Then it tells for
    /// each song whether the library has it, like PreviewMyPlaylistImport for a file. Deleted and private videos are
    /// left out. Nothing is stored; a playlist an earlier import created is named with its name of now
    /// (ExistingPlaylistId), and the import updates it.
    /// </summary>
    /// <param name="request">The playlists.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists with their songs.</response>
    /// <response code="400">An id is no YouTube playlist ID (code <c>request.invalid</c>).</response>
    /// <response code="404">A playlist does not exist or is not visible to the account (code
    /// <c>streaming.item_not_found</c>).</response>
    /// <response code="409">Not configured, not connected, the connection failed, or YouTube does not allow it for
    /// this account (code <c>streaming.restricted</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The playlists have no song (code <c>playlist.import_empty</c>).</response>
    /// <response code="429">Another preview of the profile is still running (code
    /// <c>request.too_many_requests</c>).</response>
    /// <response code="503">YouTube cannot be reached or limits the requests (codes
    /// <c>streaming.service_unavailable</c>, <c>streaming.rate_limited</c>).</response>
    [HttpPost("youtube/playlist-import-previews", Name = "PreviewYouTubePlaylistImport")]
    [EnableRateLimiting(RateLimitPolicies.ServicePlaylistPreviews)]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, RetryAfterDescription)]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewYouTubePlaylistImportAsync(
        PreviewServicePlaylistsDto request,
        CancellationToken cancellationToken)
    {
        ValidateIds(request, id => id == IServicePlaylistImportService.LikedSongsId || YouTubeId().IsMatch(id));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        StreamingResult<PlaylistImportPreview> result = await imports.PreviewYouTubeAsync(
            User.GetUserId(),
            request.PlaylistIds,
            cancellationToken);
        return Preview(result);
    }

    private void ValidateIds(PreviewServicePlaylistsDto request, Func<string, bool> isValid)
    {
        if (request.PlaylistIds is { Count: > MaxPlaylists })
        {
            return;
        }

        if (request.PlaylistIds?.Any(id => id is null || !isValid(id)) == true)
        {
            ModelState.AddValidationError("playlistIds", ValidationErrorCodeDto.InvalidFormat);
        }
    }

    private ActionResult<PlaylistImportPreviewDto> Preview(StreamingResult<PlaylistImportPreview> result)
    {
        if (!result.IsDone)
        {
            return this.StreamingProblem(result);
        }

        return result.Value.Status switch
        {
            PlaylistFileStatus.Ok => Ok(result.Value.ToDto()),
            PlaylistFileStatus.TooLarge => this.Problem(
                ProblemCodeDto.PlaylistImportTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            _ => this.Problem(ProblemCodeDto.PlaylistImportEmpty, StatusCodes.Status422UnprocessableEntity),
        };
    }

    [GeneratedRegex("^[A-Za-z0-9]{1,64}$")]
    private static partial Regex SpotifyId();

    /// <summary>
    /// A library ID of Apple Music (for example <c>p.AbCd</c>): letters, digits, dots, hyphens and underscores, but not
    /// only dots, so <c>.</c> and <c>..</c> never become a path segment of the request to Apple Music.
    /// </summary>
    [GeneratedRegex(@"^(?!\.+$)[A-Za-z0-9._-]{1,128}$")]
    private static partial Regex AppleMusicId();

    /// <summary>
    /// A YouTube playlist ID: letters, digits, hyphens and underscores.
    /// </summary>
    [GeneratedRegex("^[A-Za-z0-9_-]{2,64}$")]
    private static partial Regex YouTubeId();
}
