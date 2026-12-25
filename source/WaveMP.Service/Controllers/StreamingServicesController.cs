using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The streaming services the profile of the current session can control from WaveMP, kept apart from the own library:
/// WaveMP is only a remote control for them and never receives, stores or mixes their audio.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class StreamingServicesController(
    ISpotifyConnectionService spotify,
    IAppleMusicDeveloperTokens appleMusic) : ControllerBase
{
    /// <summary>
    /// Returns the streaming services with their state for the current profile: the Spotify connection and whether
    /// Apple Music is available on the web.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The services.</response>
    [HttpGet("streaming-services", Name = "GetMyStreamingServices")]
    [ProducesResponseType<StreamingServicesDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<StreamingServicesDto>> GetMyStreamingServicesAsync(
        CancellationToken cancellationToken)
    {
        SpotifyConnectionState state = await spotify.GetStateAsync(User.GetUserId(), cancellationToken);
        StreamingResult<AppleMusicDeveloperToken> token = await appleMusic.GetAsync(cancellationToken);
        return Ok(new StreamingServicesDto
        {
            Spotify = state.ToDto(),
            AppleMusic = new AppleMusicStateDto { Available = token.IsDone },
        });
    }

    /// <summary>
    /// Returns a developer token of Apple Music for MusicKit on the web, signed with the MusicKit key of the server.
    /// The user signs in to Apple Music in the browser through MusicKit; WaveMP stores nothing of the account. The
    /// response is not cached.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The token.</response>
    /// <response code="409">The server has no usable MusicKit key (code <c>streaming.not_configured</c>).</response>
    [NoApiKey]
    [HttpGet("apple-music/developer-token", Name = "GetAppleMusicDeveloperToken")]
    [ProducesResponseType<AppleMusicDeveloperTokenDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<AppleMusicDeveloperTokenDto>> GetAppleMusicDeveloperTokenAsync(
        CancellationToken cancellationToken)
    {
        StreamingResult<AppleMusicDeveloperToken> token = await appleMusic.GetAsync(cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return token.IsDone
            ? Ok(new AppleMusicDeveloperTokenDto { Token = token.Value.Token, ExpiresAt = token.Value.ExpiresAt })
            : this.StreamingProblem(token);
    }
}
