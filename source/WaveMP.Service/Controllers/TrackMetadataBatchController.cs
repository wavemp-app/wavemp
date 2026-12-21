using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Organizing.Automatic;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Filters;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The metadata editor of several tracks, for admins only: the values a selection of tracks shares or that differ,
/// and changes of the same fields in all of them at once. Each track is written like UpdateTrackMetadata: only its
/// audio file, never videos, with the previous tags saved first. A track gets only the changed fields whose value it
/// does not have yet; the title is never changed for several tracks.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/track-metadata/batch")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class TrackMetadataBatchController(
    ITrackMetadataBatchEditor editor,
    ILibraryCoverService covers,
    IOptions<LibraryImageOptions> imageOptions,
    IAutoOrganizeService autoOrganize) : ControllerBase
{
    /// <summary>
    /// Returns the values a selection of tracks shares (state Same with the value) or that differ (state Different),
    /// and what the changes of the request would change: per changed field the number of tracks whose value changes,
    /// the number of tracks with any change and per track the fields that change and its number. Only tracks whose
    /// tags can be written count for the tags; every track that exists counts for the cover. Nothing is written.
    /// </summary>
    /// <param name="request">The tracks in the order of the selection and the changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The values of the selection and what the changes would change.</response>
    /// <response code="400">The tracks are missing, there are more than 500 or a value is invalid (code
    /// <c>request.invalid</c>).</response>
    [HttpPost("preview", Name = "PreviewTrackMetadataBatch")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackMetadataBatchPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<TrackMetadataBatchPreviewDto>> PreviewTrackMetadataBatchAsync(
        PreviewTrackMetadataBatchDto request,
        CancellationToken cancellationToken)
    {
        TrackMetadataBatchPreview preview = await editor.PreviewAsync(request.ToRequest(), cancellationToken);
        return Ok(preview.ToDto());
    }

    /// <summary>
    /// Changes several tracks at once, one after the other in the order of the selection: the changed fields go into
    /// every track that does not have them yet (fields that are missing in the request stay as they are in every
    /// track), with numberInSelectionOrder the tracks are numbered from 1 in that order, and a cover becomes the own
    /// cover of every track as SetTrackCover sets it. A track without audio file or with a file that cannot be
    /// written is skipped and reported; the other tracks are written all the same. The picture is checked before
    /// anything is written.
    /// </summary>
    /// <param name="request">The tracks in the order of the selection, the changes and the cover.</param>
    /// <param name="cancellationToken">Aborts the request between two tracks.</param>
    /// <response code="200">What happened to each track.</response>
    /// <response code="400">The tracks are missing, there are more than 500 or a value is invalid (code
    /// <c>request.invalid</c>).</response>
    /// <response code="413">The cover is too large (code <c>cover.too_large</c>).</response>
    /// <response code="415">The cover is not a JPEG, PNG or WebP picture (code <c>cover.unsupported_format</c>).
    /// </response>
    /// <response code="422">The cover cannot be decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed (code <c>service.unavailable</c>); nothing was changed.
    /// </response>
    [HttpPost(Name = "UpdateTrackMetadataBatch")]
    [Consumes("application/json")]
    [TrackMetadataBatchLimit]
    [ProducesResponseType<TrackMetadataBatchResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<TrackMetadataBatchResultDto>> UpdateTrackMetadataBatchAsync(
        UpdateTrackMetadataBatchDto request,
        CancellationToken cancellationToken)
    {
        LibraryCoverPicture? cover = null;
        if (request.Cover is { } picture)
        {
            if (picture.Length > imageOptions.Value.MaxUploadBytes)
            {
                return this.Problem(ProblemCodeDto.CoverTooLarge, StatusCodes.Status413PayloadTooLarge);
            }

            cover = await covers.PrepareAsync(picture, cancellationToken);
            if (!cover.IsReady)
            {
                return CoverProblem(cover.Failure);
            }
        }

        TrackMetadataBatchResult result = await editor.UpdateAsync(request.ToRequest(), cancellationToken);
        Dictionary<Guid, LibraryCoverSaveResult> coverResults = [];
        if (cover is { IsReady: true })
        {
            // The tags are written; the covers follow even if the client is gone by now.
            foreach (TrackMetadataBatchItem item in result.Items
                .Where(item => item.Outcome != TrackMetadataBatchOutcome.NotFound))
            {
                coverResults[item.TrackId] = await covers.SaveAsync(
                    LibraryCoverOwner.Track(item.TrackId),
                    cover.Content,
                    releaseId: null,
                    CancellationToken.None);
            }
        }

        // The tags (or covers) of these tracks changed; while automatic organizing is on they follow the template.
        Guid[] changed = [.. result.Items
            .Where(item => item.Outcome == TrackMetadataBatchOutcome.Written
                || coverResults.ContainsKey(item.TrackId))
            .Select(item => item.TrackId)];
        if (changed.Length > 0)
        {
            await autoOrganize.EnqueueAsync(changed, AutoOrganizeTrigger.MetadataEdit, CancellationToken.None);
        }

        return Ok(result.ToDto(coverResults));
    }

    private ActionResult CoverProblem(LibraryCoverSaveStatus? failure)
    {
        return failure switch
        {
            LibraryCoverSaveStatus.UnsupportedFormat => this.Problem(
                ProblemCodeDto.CoverUnsupportedFormat,
                StatusCodes.Status415UnsupportedMediaType),
            LibraryCoverSaveStatus.Unreadable => this.Problem(
                ProblemCodeDto.CoverUnreadable,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.ServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }
}
