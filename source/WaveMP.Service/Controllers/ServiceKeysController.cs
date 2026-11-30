using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The settings of services of the server, for admins only: the keys of external services that features of the
/// server need, e.g. the API account of Last.fm for scrobbling and the API key of fanart.tv for artist pictures. The
/// keys are stored encrypted with the keys of the data folder and never returned; responses only say which values are
/// set and whether the last test worked.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/service-keys")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class ServiceKeysController(IServiceKeyService serviceKeys) : ControllerBase
{
    /// <summary>
    /// Returns every external service of the server with the state of its keys.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The services, in the order clients show them.</response>
    [HttpGet(Name = "GetServiceKeys")]
    [ProducesResponseType<ServiceKeysDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<ServiceKeysDto>> GetServiceKeysAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ServiceKeyState> states = await serviceKeys.ListAsync(null, cancellationToken);
        return Ok(states.ToDto());
    }

    /// <summary>
    /// Saves the keys of a service. A missing or empty value keeps the stored one, so one value can be changed alone.
    /// The keys are not tested on saving; their state is <c>NotTested</c> until TestServiceKey. They apply to the next
    /// request of the features that need them.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="request">The keys.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The saved keys, without the values.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field: <c>required</c> for
    /// a value that is neither sent nor stored, <c>invalid_format</c> for other characters than letters and digits,
    /// <c>max_length</c> with <c>max</c> for a value that is too long, <c>invalid_value</c> for a value the service
    /// does not have).</response>
    /// <response code="409">The keys come from environment variables (code
    /// <c>key.set_by_environment</c>).</response>
    [HttpPut("{service}", Name = "SaveServiceKey")]
    [Consumes("application/json")]
    [ProducesResponseType<ServiceKeyDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ServiceKeyDto>> SaveServiceKeyAsync(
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
            null,
            service.ToEntity(),
            request.ToValues(),
            cancellationToken);
        return ToResponse(result);
    }

    /// <summary>
    /// Removes the stored keys of a service; the features that need them are off afterwards.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The keys are removed.</response>
    /// <response code="400">An unknown service (code <c>request.invalid</c>).</response>
    /// <response code="404">No keys are stored (code <c>key.not_set</c>).</response>
    /// <response code="409">The keys come from environment variables (code
    /// <c>key.set_by_environment</c>).</response>
    [HttpDelete("{service}", Name = "DeleteServiceKey")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteServiceKeyAsync(
        ExternalServiceDto service,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<ExternalServiceDto>(service, nameof(service));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        ServiceKeyResult result = await serviceKeys.RemoveAsync(null, service.ToEntity(), cancellationToken);
        return result.Status switch
        {
            ServiceKeyOperationStatus.Done => NoContent(),
            ServiceKeyOperationStatus.NotSet => this.Problem(
                ProblemCodeDto.KeyNotSet,
                StatusCodes.Status404NotFound),
            _ => ToResponse(result),
        };
    }

    /// <summary>
    /// Tests the keys of a service with the service, with a request that changes nothing there and sends nothing about
    /// the library, and records the result as the state. A refused key gives status <c>Failed</c> with failure
    /// <c>Rejected</c>, a service that cannot be reached failure <c>Unavailable</c>. Stored keys that cannot be
    /// decrypted are not sent (failure <c>Unreadable</c>).
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The keys with the result of the test.</response>
    /// <response code="400">An unknown service (code <c>request.invalid</c>).</response>
    /// <response code="409">No keys are set (code <c>key.not_set</c>).</response>
    [HttpPost("{service}/tests", Name = "TestServiceKey")]
    [ProducesResponseType<ServiceKeyDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<ServiceKeyDto>> TestServiceKeyAsync(
        ExternalServiceDto service,
        CancellationToken cancellationToken)
    {
        this.ValidateEnum<ExternalServiceDto>(service, nameof(service));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        ServiceKeyResult result = await serviceKeys.TestAsync(null, service.ToEntity(), cancellationToken);
        return ToResponse(result);
    }

    private ActionResult ToResponse(ServiceKeyResult result)
    {
        switch (result.Status)
        {
            case ServiceKeyOperationStatus.Done when result.IsDone:
                return Ok(result.State.ToDto());
            case ServiceKeyOperationStatus.SetByEnvironment:
                return this.Problem(ProblemCodeDto.KeySetByEnvironment, StatusCodes.Status409Conflict);
            case ServiceKeyOperationStatus.NotSet:
                return this.Problem(ProblemCodeDto.KeyNotSet, StatusCodes.Status409Conflict);
            case ServiceKeyOperationStatus.Invalid:
                foreach (ServiceKeyValidationError error in result.Errors)
                {
                    ModelState.AddValidationError(
                        error.Field.ToJsonName(),
                        error.Reason.ToCode(),
                        max: error.MaxLength);
                }

                return ValidationProblem();
            case ServiceKeyOperationStatus.UnknownService:
                // Every service of the API is a service of the server today; a service of profiles is no service here.
                ModelState.AddValidationError("service", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result.Status, "Unknown status.");
        }
    }
}
