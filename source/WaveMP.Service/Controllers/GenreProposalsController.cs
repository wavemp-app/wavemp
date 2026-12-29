using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Analysis.Services;
using WaveMP.Core.Library.Reviews;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.Playlists.WantedTracks;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The genres the lookup of missing genres (job genre-lookup) proposes for tracks whose genre is unknown, for admins
/// only. The proposals are listed with the review inbox (ListTrackReviews with genreProposals=true, field
/// genreProposal). Applying writes the genre like UpdateTrackMetadataBatch: only into the audio file, never into
/// videos, with the previous tags saved first.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class GenreProposalsController(
    IGenreProposalService proposals,
    ITrackReviewService reviews,
    ISongSegmentService segments,
    IWantedTrackService wantedTracks) : ControllerBase
{
    /// <summary>
    /// Writes the proposed genres of the tracks into their audio files, one or many at once. Tracks without an open
    /// proposal, without audio file or with a file that cannot be written are skipped and reported; the other tracks
    /// are written all the same. A proposal that was applied is closed; one of a file that cannot be written stays.
    /// While automatic organizing is on, the changed tracks are queued to follow the layout template. The answer holds
    /// the written tracks as the review inbox lists them now (reviews), so a client shows their new state without
    /// loading the list again.
    /// </summary>
    /// <param name="request">The tracks.</param>
    /// <param name="cancellationToken">Aborts the request between two genres.</param>
    /// <response code="200">What happened to each track.</response>
    /// <response code="400">The tracks are missing or there are more than 500 (code <c>request.invalid</c>).
    /// </response>
    [HttpPost("genre-proposals/applications", Name = "ApplyGenreProposals")]
    [Consumes("application/json")]
    [ProducesResponseType<GenreProposalApplicationDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<GenreProposalApplicationDto>> ApplyGenreProposalsAsync(
        ApplyGenreProposalsDto request,
        CancellationToken cancellationToken)
    {
        GenreProposalApplyResult result = await proposals.ApplyAsync(request.TrackIds, cancellationToken);
        IReadOnlyList<TrackReviewRow> written = await reviews.FindAsync(
            [.. result.Items.Where(item => item.Outcome == GenreProposalApplyOutcome.Applied)
                .Select(item => item.TrackId)],
            CancellationToken.None);
        IReadOnlyList<TrackReviewDto> items = await written.ToReviewDtosAsync(
            segments,
            wantedTracks,
            proposals,
            CancellationToken.None);
        return Ok(result.ToDto(items));
    }

    /// <summary>
    /// Dismisses the proposed genre of a track: it leaves the review inbox's list of proposals and the track is not
    /// looked up again. The genre stays unknown.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The proposal was dismissed.</response>
    /// <response code="404">The track has no open proposal (code <c>genreproposal.not_found</c>).</response>
    [HttpDelete("tracks/{id:guid}/genre-proposal", Name = "DismissGenreProposal")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DismissGenreProposalAsync(Guid id, CancellationToken cancellationToken)
    {
        return await proposals.DismissAsync(id, cancellationToken)
            ? NoContent()
            : this.Problem(ProblemCodeDto.GenreProposalNotFound, StatusCodes.Status404NotFound);
    }
}
