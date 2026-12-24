using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.CdRips.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Filters;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Ripped audio CDs, for admins and the profiles the admin allowed imports (permission ImportFiles of the session; API
/// keys need the permission Upload). The desktop apps only read the disc; the server does the rest. CreateCdRip takes
/// the table of contents of the audio session and the CD-Text, UploadCdRipTrack the WAV file of each track (PCM, two
/// channels of 16 bits at 44.1 kHz, as read from the disc; nothing that reads or bypasses a copy protection is part of
/// WaveMP). Once all tracks are there, the server looks the disc up by its MusicBrainz disc ID (a similar table of
/// contents if the ID is unknown; the CD-Text is the fallback; nothing is sent while the online lookup is switched
/// off), encodes every track to FLAC with ffmpeg, writes the tags and hands the files to the import pipeline, where
/// each track becomes an import of origin Cd (GetImport). Once their imports ended, the front cover of the release
/// from the Cover Art Archive becomes the picture of the album, if it has none, and the rip is Completed. Admins see
/// the rips of all profiles, other profiles their own.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ImportFiles)]
[Route("api/v1/cd-rips")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class CdRipsController(ICdRipService rips) : ControllerBase
{
    private const string GetCdRipRoute = "GetCdRip";

    /// <summary>
    /// Starts the rip of a disc with its table of contents and CD-Text. The rip waits for the WAV files of its tracks
    /// (UploadCdRipTrack); a rip that gets no file for 24 hours fails.
    /// </summary>
    /// <param name="request">The table of contents and the CD-Text.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The rip with its disc ID and tracks; Location points to it.</response>
    /// <response code="400">The table of contents describes no disc (<c>firstTrack</c>: <c>out_of_range</c>;
    /// <c>trackOffsets</c>: <c>required</c>, <c>min_items</c>, <c>max_items</c>, <c>invalid_value</c> for offsets that
    /// are below 150 or do not ascend; <c>leadOutOffset</c>: <c>out_of_range</c>, <c>invalid_value</c> if it is not
    /// after the last track), or the CD-Text names a track that is not on the disc or one twice
    /// (<c>cdText.tracks</c>: <c>invalid_value</c>); code <c>request.invalid</c>.</response>
    [HttpPost(Name = "CreateCdRip")]
    [Consumes("application/json")]
    [ProducesResponseType<CdRipDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CdRipDto>> CreateCdRipAsync(
        CreateCdRipDto request,
        CancellationToken cancellationToken)
    {
        CreateCdRipCommand command = new(
            new DiscToc(request.FirstTrack!.Value, request.LeadOutOffset!.Value, request.TrackOffsets),
            request.CdText?.AlbumTitle,
            request.CdText?.AlbumPerformer,
            [.. (request.CdText?.Tracks ?? []).Select(track => new CdTextTrack(
                track.Number!.Value,
                track.Title,
                track.Performer))]);
        CdRipCreateResult result = await rips.CreateAsync(User.GetUserId(), command, cancellationToken);
        switch (result.Status)
        {
            case CdRipCreateStatus.Created:
                return CreatedAtRoute(GetCdRipRoute, new { id = result.Rip!.Id }, result.Rip.ToDto());
            case CdRipCreateStatus.InvalidCdTextTrack:
                ModelState.AddValidationError("cdText.tracks", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            default:
                AddTocError(result.TocProblem, request.FirstTrack.Value);
                return ValidationProblem();
        }
    }

    /// <summary>
    /// Sends the WAV file of a track as raw bytes, whole (1 GiB at most; the service takes at most the length of the
    /// track in the table of contents plus 10 seconds). Tracks can be sent in any order and at the same time; a track
    /// sent again replaces its file. Once all tracks are there, the rip waits for its turn (status Queued).
    /// </summary>
    /// <param name="id">Id of the rip.</param>
    /// <param name="number">Number of the track on the disc.</param>
    /// <param name="cancellationToken">Aborts the request; the file is dropped and can be sent again.</param>
    /// <response code="200">The rip after the file.</response>
    /// <response code="404">There is no rip with this id that the profile may see (code <c>cdrip.not_found</c>) or
    /// the disc has no track with this number (<c>cdrip.track_not_found</c>).</response>
    /// <response code="409">The rip takes no more files: all tracks are there or it ended (code
    /// <c>cdrip.not_uploading</c>).</response>
    /// <response code="413">The file is larger than the track can be (code <c>cdrip.track_too_large</c>).</response>
    /// <response code="415">The content is no WAV file (<c>cdrip.not_wave</c>) or holds no audio of a CD
    /// (<c>cdrip.not_cd_audio</c>).</response>
    /// <response code="422">The length of the audio differs from the length of the track in the table of contents by
    /// more than 10 seconds (code <c>cdrip.length_mismatch</c>).</response>
    [HttpPut("{id:guid}/tracks/{number:int}/audio", Name = "UploadCdRipTrack")]
    [CdRipTrackUploadLimit]
    [RequestSizeLimit(CdRipLimits.MaxTrackBytes + UploadLimitAttribute.MultipartOverheadBytes)]
    [BinaryRequestBody("audio/wav")]
    [ProducesResponseType<CdRipDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<CdRipDto>> UploadCdRipTrackAsync(
        Guid id,
        int number,
        CancellationToken cancellationToken)
    {
        CdRipUploadResult result = await rips.UploadTrackAsync(
            id,
            Viewer(),
            number,
            Request.Body,
            cancellationToken);
        return result.Status switch
        {
            CdRipUploadStatus.Uploaded => Ok(result.Rip!.ToDto()),
            CdRipUploadStatus.NotFound => this.Problem(ProblemCodeDto.CdRipNotFound, StatusCodes.Status404NotFound),
            CdRipUploadStatus.TrackNotFound => this.Problem(
                ProblemCodeDto.CdRipTrackNotFound,
                StatusCodes.Status404NotFound),
            CdRipUploadStatus.NotUploading => this.Problem(
                ProblemCodeDto.CdRipNotUploading,
                StatusCodes.Status409Conflict),
            CdRipUploadStatus.TooLarge => this.Problem(
                ProblemCodeDto.CdRipTrackTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            CdRipUploadStatus.NotWave => this.Problem(
                ProblemCodeDto.CdRipNotWave,
                StatusCodes.Status415UnsupportedMediaType),
            CdRipUploadStatus.NotCdAudio => this.Problem(
                ProblemCodeDto.CdRipNotCdAudio,
                StatusCodes.Status415UnsupportedMediaType),
            _ => this.Problem(ProblemCodeDto.CdRipLengthMismatch, StatusCodes.Status422UnprocessableEntity),
        };
    }

    /// <summary>
    /// Lists the rips, the newest first: of all profiles for admins (only their own with <c>mine</c>), otherwise the
    /// own ones. Finished rips stay in the list for 30 days by default.
    /// </summary>
    /// <param name="offset">Number of rips to skip.</param>
    /// <param name="limit">Maximum number of rips of the page.</param>
    /// <param name="mine">Only the rips of the current profile; for admins, who see all otherwise.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of rips.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListCdRips")]
    [ProducesResponseType<PageDto<CdRipDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<CdRipDto>>> ListCdRipsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] bool mine = false,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<CdRip> page = await rips.ListAsync(Viewer(), offset, limit, mine, cancellationToken);
        return Ok(page.ToDto(rip => rip.ToDto()));
    }

    /// <summary>
    /// Returns a rip with its tracks, progress and result.
    /// </summary>
    /// <param name="id">Id of the rip.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The rip.</response>
    /// <response code="404">There is no rip with this id that the profile may see (code
    /// <c>cdrip.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = GetCdRipRoute)]
    [ProducesResponseType<CdRipDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<CdRipDto>> GetCdRipAsync(Guid id, CancellationToken cancellationToken)
    {
        return await rips.GetAsync(id, Viewer(), cancellationToken) is { } rip
            ? Ok(rip.ToDto())
            : this.Problem(ProblemCodeDto.CdRipNotFound, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Removes a rip from the list with its WAV files, e.g. to cancel it; the imports of its tracks and the songs
    /// they became stay.
    /// </summary>
    /// <param name="id">Id of the rip.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The rip is removed.</response>
    /// <response code="404">There is no rip with this id that the profile may see (code
    /// <c>cdrip.not_found</c>).</response>
    /// <response code="409">The rip is processed or waits for the imports of its tracks (code
    /// <c>cdrip.in_progress</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteCdRip")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteCdRipAsync(Guid id, CancellationToken cancellationToken)
    {
        return await rips.RemoveAsync(id, Viewer(), cancellationToken) switch
        {
            CdRipRemoveStatus.Removed => NoContent(),
            CdRipRemoveStatus.NotFound => this.Problem(ProblemCodeDto.CdRipNotFound, StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.CdRipInProgress, StatusCodes.Status409Conflict),
        };
    }

    private void AddTocError(DiscTocProblem? problem, int firstTrack)
    {
        switch (problem)
        {
            case DiscTocProblem.FirstTrackOutOfRange:
                ModelState.AddValidationError(
                    "firstTrack",
                    ValidationErrorCodeDto.OutOfRange,
                    1,
                    DiscToc.MaxTrackNumber);
                break;
            case DiscTocProblem.NoTracks:
                ModelState.AddValidationError("trackOffsets", ValidationErrorCodeDto.MinItems, min: 1);
                break;
            case DiscTocProblem.TooManyTracks:
                ModelState.AddValidationError(
                    "trackOffsets",
                    ValidationErrorCodeDto.MaxItems,
                    max: DiscToc.MaxTrackNumber - firstTrack + 1);
                break;
            case DiscTocProblem.LeadOutOutOfRange:
                ModelState.AddValidationError("leadOutOffset", ValidationErrorCodeDto.InvalidValue);
                break;
            default:
                ModelState.AddValidationError("trackOffsets", ValidationErrorCodeDto.InvalidValue);
                break;
        }
    }

    private CdRipViewer Viewer()
    {
        return new CdRipViewer(User.GetUserId(), User.IsInRole(nameof(UserRole.Admin)));
    }
}
