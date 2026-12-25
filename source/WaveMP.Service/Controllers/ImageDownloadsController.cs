using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Images.Downloads;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Loads pictures from addresses for the clients, e.g. a picture dragged from another browser tab, where only its
/// address arrives. The client sets the loaded picture like a picture from a file afterwards, so it is stored by the
/// server and never linked.
/// </summary>
[ApiController]
[Authorize]
[NoApiKey]
[Route("api/v1/image-downloads")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class ImageDownloadsController(IImageDownloader downloader, IPlaylistService playlists)
    : ControllerBase
{
    /// <summary>
    /// Loads a picture once from an http or https address on the internet (from the local network only if the server
    /// allows it with <c>ImageDownloads__AllowLocalNetwork</c>; never from the server itself or from link-local
    /// addresses) and returns it unchanged. Only admins, or the owner of the playlist named in
    /// <c>playlistId</c>; never with an API key. The server follows at most 3 redirects, waits at most 20 seconds,
    /// loads at most 10 MiB and accepts only JPEG, PNG and WebP pictures that can be decoded, recognized by their
    /// content. No cookies or credentials are sent. Whatever fails, the answer is the same (code
    /// <c>image.not_loaded</c>), so the server cannot be used to explore the network.
    /// </summary>
    /// <param name="request">The address and, for a playlist cover, the playlist.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>): <c>url</c> missing
    /// (<c>required</c>) or longer than 2048 characters (<c>max_length</c>).</response>
    /// <response code="403">Without <c>playlistId</c>, the profile of the session is not an admin.</response>
    /// <response code="404">The playlist does not exist or belongs to another profile (code
    /// <c>playlist.not_found</c>).</response>
    /// <response code="422">The picture could not be loaded (code <c>image.not_loaded</c>).</response>
    [HttpPost(Name = "CreateImageDownload")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<IActionResult> CreateImageDownloadAsync(
        [FromBody] ImageDownloadRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.PlaylistId is { } playlistId)
        {
            if (await playlists.GetAsync(User.GetUserId(), playlistId, cancellationToken) is null)
            {
                return this.Problem(ProblemCodeDto.PlaylistNotFound, StatusCodes.Status404NotFound);
            }
        }
        else if (!User.IsInRole(nameof(UserRole.Admin)))
        {
            return this.Problem(ProblemCodeDto.AuthForbidden, StatusCodes.Status403Forbidden);
        }

        ImageDownloadResult result = await downloader.DownloadAsync(request.Url, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return result is { Content: { } content, ContentType: { } contentType }
            ? File(content, contentType)
            : this.Problem(ProblemCodeDto.ImageNotLoaded, StatusCodes.Status422UnprocessableEntity);
    }
}
