using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Trash.Deletions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Deleting tracks and single files of them, for admins only (permission DeleteSongs). WaveMP never deletes a file of
/// a media folder directly: the files go into the trash of their media folder (see ListTrashedFiles), where the admin
/// can restore them until their days are up. A track keeps its plays, ratings, playlist entries and favorites while
/// it has an audio or a video file left; they go only with the whole track. Deleting files that leave a track without
/// an audio and a video file deletes the whole track with all its files. The previews show beforehand what goes.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/tracks/{id:guid}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class TrackDeletionsController(ITrackDeletionService deletions) : ControllerBase
{
    /// <summary>
    /// Shows what deleting the whole track removes: all its files with their sizes, and the plays, ratings, playlist
    /// entries and favorites of all profiles that go with it. Changes nothing.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What the deletion removes.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("deletion-preview", Name = "GetTrackDeletionPreview")]
    [ProducesResponseType<TrackDeletionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TrackDeletionDto>> GetTrackDeletionPreviewAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return ToResponse(await deletions.PreviewAsync(id, null, cancellationToken));
    }

    /// <summary>
    /// Deletes the whole track: moves all its files into the trash (all or none) and removes the track with its
    /// plays, ratings, playlist entries and favorites from the library. Albums and artists without tracks go with it.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request until the files are moved.</param>
    /// <response code="200">What the deletion removed.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The media folder of the track is not available (code <c>track.source_unavailable</c>) or
    /// a file cannot be moved into the trash (code <c>track.not_deletable</c>); nothing was deleted.</response>
    [HttpDelete(Name = "DeleteTrack")]
    [ProducesResponseType<TrackDeletionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackDeletionDto>> DeleteTrackAsync(Guid id, CancellationToken cancellationToken)
    {
        return ToResponse(await deletions.DeleteAsync(id, null, cancellationToken));
    }

    /// <summary>
    /// Shows what deleting files of the track removes: the files with their sizes and how many files the track keeps.
    /// If no audio and no video file would be left, the whole track goes (deletesSong) with all its files and the data
    /// of the profiles, as with DeleteTrack. Changes nothing.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The files.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What the deletion removes.</response>
    /// <response code="400">The files are missing or more than 100 (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or a file is no file of the track
    /// (code <c>track.file_not_found</c>).</response>
    [HttpPost("file-deletions/preview", Name = "PreviewTrackFileDeletion")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackDeletionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TrackDeletionDto>> PreviewTrackFileDeletionAsync(
        Guid id,
        TrackFileDeletionDto request,
        CancellationToken cancellationToken)
    {
        return ToResponse(await deletions.PreviewAsync(id, request.FileIds, cancellationToken));
    }

    /// <summary>
    /// Deletes files of the track, for example a bad audio file: moves them into the trash (all or none) and reads the
    /// folder of the track again, so it plays the best of the files left. The track keeps its plays, ratings, playlist
    /// entries and favorites. If no audio and no video file would be left, the whole track goes with all its files and
    /// the data of the profiles, as with DeleteTrack; PreviewTrackFileDeletion says so beforehand.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The files.</param>
    /// <param name="cancellationToken">Aborts the request until the files are moved.</param>
    /// <response code="200">What the deletion removed.</response>
    /// <response code="400">The files are missing or more than 100 (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or a file is no file of the track
    /// (code <c>track.file_not_found</c>).</response>
    /// <response code="409">The media folder of the track is not available (code <c>track.source_unavailable</c>) or
    /// a file cannot be moved into the trash (code <c>track.not_deletable</c>); nothing was deleted.</response>
    [HttpPost("file-deletions", Name = "DeleteTrackFiles")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackDeletionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackDeletionDto>> DeleteTrackFilesAsync(
        Guid id,
        TrackFileDeletionDto request,
        CancellationToken cancellationToken)
    {
        return ToResponse(await deletions.DeleteAsync(id, request.FileIds, cancellationToken));
    }

    private ActionResult<TrackDeletionDto> ToResponse(TrackDeletionResult result)
    {
        return result.Status switch
        {
            TrackDeletionStatus.Done => Ok(result.Preview!.ToDto()),
            TrackDeletionStatus.TrackNotFound =>
                this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
            TrackDeletionStatus.FileNotFound =>
                this.Problem(ProblemCodeDto.TrackFileNotFound, StatusCodes.Status404NotFound),
            TrackDeletionStatus.SourceUnavailable =>
                this.Problem(ProblemCodeDto.TrackSourceUnavailable, StatusCodes.Status409Conflict),
            _ => this.Problem(ProblemCodeDto.TrackNotDeletable, StatusCodes.Status409Conflict),
        };
    }
}
