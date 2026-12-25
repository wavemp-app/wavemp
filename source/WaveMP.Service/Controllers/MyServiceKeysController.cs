using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The settings of services of the profile of the current session: the keys of external services that belong to a
/// single profile, e.g. its own developer app at Spotify. Every profile only sees and changes its own keys. The keys
/// are stored encrypted with the keys of the data folder and never returned; responses only say which values are set
/// and whether the last test worked.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/service-keys")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MyServiceKeysController(
    IServiceKeyService serviceKeys,
    ISpotifyConnectionService spotify) : ControllerBase
{
    /// <summary>
    /// Returns every external service of profiles with the state of the keys of the current profile.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The services, in the order clients show them.</response>
    [HttpGet(Name = "GetMyServiceKeys")]
    [ProducesResponseType<ServiceKeysDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<ServiceKeysDto>> GetMyServiceKeysAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ServiceKeyState> states = await serviceKeys.ListAsync(User.GetUserId(), cancellationToken);
        return Ok(states.ToDto());
    }

    /// <summary>
    /// Saves the keys of a service of the current profile. A missing or empty value keeps the stored one. The keys are
    /// not tested on saving; their state is <c>NotTested</c> until TestMyServiceKey. A connected Spotify account only
    /// keeps working with the app it was connected with; after another client ID it has to be connected again.
    /// </summary>
    /// <param name="service">The service; only services of profiles (<c>Spotify</c>).</param>
    /// <param name="request">The keys.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The saved keys, without the values.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field: <c>required</c>,
    /// <c>invalid_format</c>, <c>max_length</c> with <c>max</c>, <c>invalid_value</c> for a value the service does not
    /// have; <c>invalid_value</c> for <c>service</c> if it is a service of the server).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    [NoApiKey]
    [HttpPut("{service}", Name = "SaveMyServiceKey")]
    [Consumes("application/json")]
    [ProducesResponseType<ServiceKeyDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ServiceKeyDto>> SaveMyServiceKeyAsync(
        ExternalServiceDto service,
        SaveServiceKeyDto request,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<ExternalServiceDto>(service, nameof(service));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        ServiceKeyResult result = await serviceKeys.SaveAsync(
            User.GetUserId(),
            service.ToEntity(),
            request.ToValues(),
            cancellationToken);
        return this.ServiceKeyResponse(result);
    }

    /// <summary>
    /// Removes the keys of a service of the current profile. Removing the Spotify app also disconnects the Spotify
    /// account, since its connection only works with that app.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The keys are removed.</response>
    /// <response code="400">An unknown service or a service of the server (code <c>request.invalid</c>).</response>
    /// <response code="404">No keys are stored (code <c>key.not_set</c>).</response>
    [NoApiKey]
    [HttpDelete("{service}", Name = "DeleteMyServiceKey")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DeleteMyServiceKeyAsync(
        ExternalServiceDto service,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<ExternalServiceDto>(service, nameof(service));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Guid userId = User.GetUserId();
        ServiceKeyResult result = await serviceKeys.RemoveAsync(userId, service.ToEntity(), cancellationToken);
        if (result.Status == ServiceKeyOperationStatus.Done && service.ToEntity() == ExternalService.Spotify)
        {
            await spotify.DisconnectAsync(userId, cancellationToken);
        }

        return result.Status switch
        {
            ServiceKeyOperationStatus.Done => NoContent(),
            ServiceKeyOperationStatus.NotSet => this.Problem(ProblemCodeDto.KeyNotSet, StatusCodes.Status404NotFound),
            _ => this.ServiceKeyResponse(result),
        };
    }

    /// <summary>
    /// Tests the keys of a service of the current profile with the service, with a request that changes nothing there
    /// (Spotify: a token of the app itself), and records the result as the state.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The keys with the result of the test.</response>
    /// <response code="400">An unknown service or a service of the server (code <c>request.invalid</c>).</response>
    /// <response code="409">No keys are set (code <c>key.not_set</c>).</response>
    [HttpPost("{service}/tests", Name = "TestMyServiceKey")]
    [ProducesResponseType<ServiceKeyDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ServiceKeyDto>> TestMyServiceKeyAsync(
        ExternalServiceDto service,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<ExternalServiceDto>(service, nameof(service));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        ServiceKeyResult result = await serviceKeys.TestAsync(User.GetUserId(), service.ToEntity(), cancellationToken);
        return this.ServiceKeyResponse(result);
    }
}
