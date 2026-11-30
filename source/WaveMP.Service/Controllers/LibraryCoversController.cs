using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Library.Covers;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Sets the covers of albums and songs; only admins. The pictures come from GetAlbumCover and GetTrackCover.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class LibraryCoversController(ILibraryCoverService covers, IOptions<LibraryImageOptions> options)
    : ControllerBase
{
    /// <summary>
    /// Sets the cover of an album from the raw bytes of a JPEG, PNG or WebP picture (10 MiB at most by default). The
    /// server decodes the picture and writes it anew as JPEG without its metadata (at most 2000 pixels wide and high)
    /// into the folder of the album: <c>cover.jpg</c> if no other album has songs there, otherwise
    /// <c>Title.album.jpg</c>. The pictures there that would hide it are moved into the data folder first. If the
    /// media folder cannot be written or has no unambiguous place, the cover is kept in the data folder
    /// (<c>storage</c> DataFolder). Replaces the cover the album showed.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the new cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    /// <response code="413">The picture is too large (code <c>cover.too_large</c>).</response>
    /// <response code="415">The content is not a JPEG, PNG or WebP picture (code
    /// <c>cover.unsupported_format</c>).</response>
    /// <response code="422">The picture cannot be decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed or stored (code <c>service.unavailable</c>).</response>
    [HttpPut("api/v1/albums/{id:guid}/cover", Name = "SetAlbumCover")]
    [BinaryRequestBody(ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP)]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<ActionResult<LibraryCoverDto>> SetAlbumCoverAsync(Guid id, CancellationToken cancellationToken)
    {
        return SetAsync(LibraryCoverOwner.Album(id), ProblemCodeDto.AlbumNotFound, cancellationToken);
    }

    /// <summary>
    /// Sets the own cover of a song from the raw bytes of a JPEG, PNG or WebP picture (10 MiB at most by default). The
    /// server decodes the picture and writes it anew as JPEG without its metadata (at most 2000 pixels wide and high)
    /// with the name of the song next to it (<c>Song.jpg</c>); pictures of the same name are moved into the data
    /// folder first. If the folder cannot be written, the cover is kept in the data folder (<c>storage</c>
    /// DataFolder). Whether the song shows it before the cover of its album follows its cover rule.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the new cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    /// <response code="413">The picture is too large (code <c>cover.too_large</c>).</response>
    /// <response code="415">The content is not a JPEG, PNG or WebP picture (code
    /// <c>cover.unsupported_format</c>).</response>
    /// <response code="422">The picture cannot be decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed or stored (code <c>service.unavailable</c>).</response>
    [HttpPut("api/v1/tracks/{id:guid}/cover", Name = "SetTrackCover")]
    [BinaryRequestBody(ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP)]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<ActionResult<LibraryCoverDto>> SetTrackCoverAsync(Guid id, CancellationToken cancellationToken)
    {
        return SetAsync(LibraryCoverOwner.Track(id), ProblemCodeDto.TrackNotFound, cancellationToken);
    }

    private async Task<ActionResult<LibraryCoverDto>> SetAsync(
        LibraryCoverOwner owner,
        ProblemCodeDto notFound,
        CancellationToken cancellationToken)
    {
        byte[]? content = await Request.ReadLimitedBodyAsync(options.Value.MaxUploadBytes, cancellationToken);
        if (content is null)
        {
            return this.Problem(ProblemCodeDto.CoverTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        LibraryCoverSaveResult result = await covers.UploadAsync(owner, content, cancellationToken: cancellationToken);
        return result switch
        {
            { Status: LibraryCoverSaveStatus.Saved, Storage: { } storage } => Ok(new LibraryCoverDto
            {
                Storage = storage == LibraryImageStorage.MediaFolder
                    ? LibraryImageStorageDto.MediaFolder
                    : LibraryImageStorageDto.DataFolder,
            }),
            { Status: LibraryCoverSaveStatus.NotFound } => this.Problem(notFound, StatusCodes.Status404NotFound),
            { Status: LibraryCoverSaveStatus.UnsupportedFormat } => this.Problem(
                ProblemCodeDto.CoverUnsupportedFormat,
                StatusCodes.Status415UnsupportedMediaType),
            { Status: LibraryCoverSaveStatus.Unreadable } => this.Problem(
                ProblemCodeDto.CoverUnreadable,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.ServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }
}
