using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Collection.Dislikes;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The thumbs down of the current profile for songs: a random selection (shuffle all songs, autoplay, the random songs
/// of Subsonic apps) never chooses a song with the thumbs down, while explicit playback of an album, a playlist, an
/// artist or a single song still plays it. A song is never a favorite and disliked at once: the thumbs down takes back
/// the favorite and the other way round. Giving and taking back are idempotent. The thumbs down is private to the
/// profile and disappears with its song when a scan removes it.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/dislikes")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class DislikesController(IDislikeService dislikes, IDeviceCoordinator devices) : ControllerBase
{
    /// <summary>
    /// Gives a track the thumbs down of the current profile and takes back its favorite (see AddMyFavoriteTrack). A
    /// track disliked before keeps the time of its thumbs down. The active device of the profile learns it over the
    /// real-time connection (TrackDisliked in asyncapi.yaml) while it allows remote control: a radio it plays skips the
    /// track at once if it plays now and the setting radio.skipDisliked is on, and takes it out of its waiting songs in
    /// any case. Albums, playlists and the queue never skip because of a thumbs down.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The track has the thumbs down and is no favorite.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or the profile was deleted in the
    /// meantime (code <c>user.not_found</c>).</response>
    [HttpPut("tracks/{id:guid}", Name = "AddMyDislikedTrack")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> AddMyDislikedTrackAsync(Guid id, CancellationToken cancellationToken)
    {
        Guid userId = User.GetUserId();
        DislikeStatus status = await dislikes.AddAsync(userId, id, cancellationToken);
        if (status != DislikeStatus.Done)
        {
            return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
        }

        await devices.NotifyTrackDislikedAsync(userId, id, CancellationToken.None);
        return NoContent();
    }

    /// <summary>
    /// Takes back the thumbs down of the current profile for a track; also succeeds if the track has none.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The track has no thumbs down.</response>
    [HttpDelete("tracks/{id:guid}", Name = "RemoveMyDislikedTrack")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveMyDislikedTrackAsync(Guid id, CancellationToken cancellationToken)
    {
        await dislikes.RemoveAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}
