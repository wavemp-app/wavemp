using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Merging.Duplicates;
using WaveMP.Core.Merging.Merges;
using WaveMP.Core.Merging.Splits;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Merging songs and splitting a song, for admins only (permission MergeSongs). A merge joins songs that are the same,
/// for example an old audio file and a later video whose file names differ, or duplicates of the same kind: the song
/// that stays keeps its id and gets the plays, ratings, favorites, playlist entries, lyrics and pictures of the songs
/// that go. A split is the opposite, for files of one song that do not belong together. The previews show beforehand
/// what happens; nothing is merged or split without the confirming request. Files are never deleted: files a merge
/// does not keep go into the trash (see ListTrashedFiles). The duplicate suggestions of the review area list possible
/// duplicates of a song; "not the same song" dismisses a suggestion for good, and a split marks its two songs so.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class TrackMergesController(
    ITrackDuplicateService duplicates,
    ITrackMergeService merges,
    ITrackSplitService splits) : ControllerBase
{
    /// <summary>
    /// Lists the possible duplicates of a track: other tracks of the same media folder with the same artist and the
    /// same title, compared normalized (case, accents and punctuation do not matter), whose duration differs by at
    /// most a few seconds (LibraryCheck__DuplicateDurationTolerance, 5 seconds by default). Tracks marked as "not the
    /// same song" are left out. Sorted by title and folder.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="offset">Number of tracks to skip.</param>
    /// <param name="limit">Maximum number of tracks of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of possible duplicates.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("tracks/{id:guid}/duplicates", Name = "ListTrackDuplicates")]
    [ProducesResponseType<PageDto<TrackDuplicateDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrackDuplicateDto>>> ListTrackDuplicatesAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        Page<TrackDuplicate>? page = await duplicates.ListDuplicatesAsync(id, offset, limit, cancellationToken);
        return page is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(page.ToDto(duplicate => duplicate.ToDto()));
    }

    /// <summary>
    /// Lists the tracks marked as "not the same song" as a track, newest first: by a split or because the admin
    /// dismissed a duplicate suggestion. They are never suggested as duplicates of the track until the mark is taken
    /// back (UnmarkTracksDistinct).
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="offset">Number of tracks to skip.</param>
    /// <param name="limit">Maximum number of tracks of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of tracks.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("tracks/{id:guid}/distinctions", Name = "ListTrackDistinctions")]
    [ProducesResponseType<PageDto<TrackDistinctionDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrackDistinctionDto>>> ListTrackDistinctionsAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        Page<TrackDuplicateRow>? page = await duplicates.ListDistinctionsAsync(id, offset, limit, cancellationToken);
        return page is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(page.ToDto(song => song.ToDistinctionDto()));
    }

    /// <summary>
    /// Marks two tracks as "not the same song", for example to dismiss a duplicate suggestion for good. Idempotent: a
    /// pair that is marked already stays as it is. The library check no longer reports them as possible duplicates of
    /// each other.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="otherId">Id of the other track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The tracks are marked.</response>
    /// <response code="400">Both ids are the same track (code <c>request.invalid</c>, <c>otherId</c>
    /// <c>invalid_value</c>).</response>
    /// <response code="404">A track does not exist (code <c>track.not_found</c>).</response>
    [HttpPut("tracks/{id:guid}/distinctions/{otherId:guid}", Name = "MarkTracksDistinct")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> MarkTracksDistinctAsync(
        Guid id,
        Guid otherId,
        CancellationToken cancellationToken)
    {
        return ToResponse(await duplicates.MarkDistinctAsync(id, otherId, cancellationToken));
    }

    /// <summary>
    /// Takes back that two tracks are "not the same song", so they may be suggested as duplicates again.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="otherId">Id of the other track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The mark is gone.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or the tracks are not marked
    /// (code <c>track.distinction_not_found</c>).</response>
    [HttpDelete("tracks/{id:guid}/distinctions/{otherId:guid}", Name = "UnmarkTracksDistinct")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> UnmarkTracksDistinctAsync(
        Guid id,
        Guid otherId,
        CancellationToken cancellationToken)
    {
        return ToResponse(await duplicates.UnmarkDistinctAsync(id, otherId, cancellationToken));
    }

    /// <summary>
    /// Shows what merging tracks into one does, with the audio file and video WaveMP proposes (the best ones). Changes
    /// nothing.
    /// </summary>
    /// <param name="request">The tracks and the files to keep.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What the merge does.</response>
    /// <response code="400">Fewer than 2 or more than 10 different tracks (code <c>request.invalid</c>).</response>
    /// <response code="404">A track does not exist (code <c>track.not_found</c>) or a chosen file is no audio file or
    /// video of the tracks (code <c>track.file_not_found</c>).</response>
    /// <response code="409">The tracks lie in different media folders (code <c>track.sources_differ</c>), the media
    /// folder is not available (code <c>track.source_unavailable</c>) or a file that is not part of the merge has a
    /// name a file would get (code <c>track.name_taken</c>).</response>
    [HttpPost("track-merges/preview", Name = "PreviewTrackMerge")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackMergeDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackMergeDto>> PreviewTrackMergeAsync(
        MergeTracksDto request,
        CancellationToken cancellationToken)
    {
        return ToResponse(await merges.PreviewAsync(ToRequest(request), cancellationToken));
    }

    /// <summary>
    /// Merges tracks into one. The track of the kept video stays, otherwise the track of the kept audio file; it keeps
    /// its id, folder and base name. The kept audio file of another track gets its folder and base name (with its own
    /// extension), so the merged track switches between audio and video; pictures and lyrics files of the other tracks
    /// follow. Audio files and videos the merged track does not keep, and pictures or lyrics whose name it has already,
    /// go into the trash. The plays, ratings, favorites, playlist entries, queues, lyrics and pictures of the other
    /// tracks move to it by id (where a profile has a rating, favorite or thumbs down for both, the one of the track
    /// that stays wins), and the other tracks leave the library. All or nothing; a merge can be undone with a split
    /// as far as the files allow.
    /// </summary>
    /// <param name="request">The tracks and the files to keep.</param>
    /// <param name="cancellationToken">Aborts the request until the files are moved.</param>
    /// <response code="200">What the merge did.</response>
    /// <response code="400">Fewer than 2 or more than 10 different tracks (code <c>request.invalid</c>).</response>
    /// <response code="404">A track does not exist (code <c>track.not_found</c>) or a chosen file is no audio file or
    /// video of the tracks (code <c>track.file_not_found</c>).</response>
    /// <response code="409">The tracks lie in different media folders (code <c>track.sources_differ</c>), the media
    /// folder is not available (code <c>track.source_unavailable</c>), a file that is not part of the merge has a name
    /// a file would get (code <c>track.name_taken</c>) or a file cannot be moved (code <c>track.not_movable</c>);
    /// nothing was changed.</response>
    [HttpPost("track-merges", Name = "MergeTracks")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackMergeDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackMergeDto>> MergeTracksAsync(
        MergeTracksDto request,
        CancellationToken cancellationToken)
    {
        return ToResponse(await merges.MergeAsync(ToRequest(request), cancellationToken));
    }

    /// <summary>
    /// Shows what splitting a track does, with the base name WaveMP proposes for the chosen files (the base name of the
    /// track with " (Video)" for videos, " (Audio)" for audio files, otherwise " (2)"; with a number if that is taken).
    /// Without files it lists the files of the track only. Changes nothing.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The files of the new track and its base name.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What the split does.</response>
    /// <response code="400">More than 100 files, or a base name that is no valid file name, the base name of the
    /// track or too long (code <c>request.invalid</c>, <c>baseName</c> <c>invalid_format</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or a file is no file of the track
    /// (code <c>track.file_not_found</c>).</response>
    /// <response code="409">One of the two tracks would have no audio file and no video (code
    /// <c>track.split_needs_media</c>) or the base name is taken in the folder (code
    /// <c>track.name_taken</c>).</response>
    [HttpPost("tracks/{id:guid}/splits/preview", Name = "PreviewTrackSplit")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackSplitDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackSplitDto>> PreviewTrackSplitAsync(
        Guid id,
        SplitTrackDto request,
        CancellationToken cancellationToken)
    {
        TrackSplitResult result = await splits.PreviewAsync(ToRequest(id, request), cancellationToken);
        return result.Preview is { } preview ? Ok(preview.ToDto()) : SplitProblem(result.Status);
    }

    /// <summary>
    /// Splits a track into two: the chosen files get the new base name in the folder of the track (renamed, never
    /// copied, all or none), so the next scan does not group them again, and become a new track that reads its
    /// metadata from its files. The track keeps its id, plays, ratings, favorites, playlist entries and lyrics. The
    /// two tracks are marked as "not the same song" (see ListTrackDistinctions).
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The files of the new track and its base name.</param>
    /// <param name="cancellationToken">Aborts the request until the files are renamed.</param>
    /// <response code="201">What the split did, with the id of the new track; Location is the new track.</response>
    /// <response code="400">More than 100 files, or a base name that is no valid file name, the base name of the
    /// track or too long (code <c>request.invalid</c>, <c>baseName</c> <c>invalid_format</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or a file is no file of the track
    /// (code <c>track.file_not_found</c>).</response>
    /// <response code="409">One of the two tracks would have no audio file and no video, also without files (code
    /// <c>track.split_needs_media</c>), the base name is taken in the folder (code <c>track.name_taken</c>), the media
    /// folder is not available (code <c>track.source_unavailable</c>) or a file cannot be renamed (code
    /// <c>track.not_movable</c>); nothing was changed.</response>
    [HttpPost("tracks/{id:guid}/splits", Name = "SplitTrack")]
    [Consumes("application/json")]
    [ProducesResponseType<TrackSplitDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackSplitDto>> SplitTrackAsync(
        Guid id,
        SplitTrackDto request,
        CancellationToken cancellationToken)
    {
        TrackSplitResult result = await splits.SplitAsync(ToRequest(id, request), cancellationToken);
        return result.Preview is { NewTrackId: { } newTrackId } preview
            ? CreatedAtRoute("GetTrack", new { id = newTrackId }, preview.ToDto())
            : SplitProblem(result.Status);
    }

    private static TrackMergeRequest ToRequest(MergeTracksDto request)
    {
        return new TrackMergeRequest(request.TrackIds, request.AudioFileId, request.VideoFileId);
    }

    private static TrackSplitRequest ToRequest(Guid id, SplitTrackDto request)
    {
        return new TrackSplitRequest(id, request.FileIds, request.BaseName);
    }

    private IActionResult ToResponse(TrackDistinctionStatus status)
    {
        switch (status)
        {
            case TrackDistinctionStatus.Done:
                return NoContent();
            case TrackDistinctionStatus.SameTrack:
                ModelState.AddValidationError("otherId", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            case TrackDistinctionStatus.NotMarked:
                return this.Problem(ProblemCodeDto.TrackDistinctionNotFound, StatusCodes.Status404NotFound);
            default:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
        }
    }

    private ActionResult<TrackMergeDto> ToResponse(TrackMergeResult result)
    {
        switch (result.Status)
        {
            case TrackMergeStatus.Done:
                return Ok(result.Preview!.ToDto());
            case TrackMergeStatus.Invalid:
                ModelState.AddValidationError(
                    "trackIds",
                    ValidationErrorCodeDto.MinItems,
                    min: 2,
                    max: MergeTracksDto.MaxTracks);
                return ValidationProblem();
            case TrackMergeStatus.TrackNotFound:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
            case TrackMergeStatus.FileNotFound:
                return this.Problem(ProblemCodeDto.TrackFileNotFound, StatusCodes.Status404NotFound);
            case TrackMergeStatus.SourcesDiffer:
                return this.Problem(ProblemCodeDto.TrackSourcesDiffer, StatusCodes.Status409Conflict);
            case TrackMergeStatus.SourceUnavailable:
                return this.Problem(ProblemCodeDto.TrackSourceUnavailable, StatusCodes.Status409Conflict);
            case TrackMergeStatus.NameTaken:
                return this.Problem(ProblemCodeDto.TrackNameTaken, StatusCodes.Status409Conflict);
            default:
                return this.Problem(ProblemCodeDto.TrackNotMovable, StatusCodes.Status409Conflict);
        }
    }

    private ActionResult SplitProblem(TrackSplitStatus status)
    {
        switch (status)
        {
            case TrackSplitStatus.InvalidName:
                ModelState.AddValidationError("baseName", ValidationErrorCodeDto.InvalidFormat);
                return ValidationProblem();
            case TrackSplitStatus.TrackNotFound:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
            case TrackSplitStatus.FileNotFound:
                return this.Problem(ProblemCodeDto.TrackFileNotFound, StatusCodes.Status404NotFound);
            case TrackSplitStatus.NeedsMedia:
                return this.Problem(ProblemCodeDto.TrackSplitNeedsMedia, StatusCodes.Status409Conflict);
            case TrackSplitStatus.NameTaken:
                return this.Problem(ProblemCodeDto.TrackNameTaken, StatusCodes.Status409Conflict);
            case TrackSplitStatus.SourceUnavailable:
                return this.Problem(ProblemCodeDto.TrackSourceUnavailable, StatusCodes.Status409Conflict);
            default:
                return this.Problem(ProblemCodeDto.TrackNotMovable, StatusCodes.Status409Conflict);
        }
    }
}
