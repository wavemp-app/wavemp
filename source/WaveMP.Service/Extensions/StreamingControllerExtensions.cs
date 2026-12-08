using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Extensions;

public static class StreamingControllerExtensions
{
    /// <summary>
    /// The problem of a request to a streaming service that did not succeed.
    /// </summary>
    public static ObjectResult StreamingProblem<T>(this ControllerBase controller, StreamingResult<T> result)
    {
        return result.Status switch
        {
            StreamingStatus.NotConfigured => controller.Problem(
                ProblemCodeDto.StreamingNotConfigured,
                StatusCodes.Status409Conflict),
            StreamingStatus.NotConnected => controller.Problem(
                ProblemCodeDto.StreamingNotConnected,
                StatusCodes.Status409Conflict),
            StreamingStatus.AuthorizationFailed => controller.Problem(
                ProblemCodeDto.StreamingAuthorizationFailed,
                StatusCodes.Status409Conflict),
            StreamingStatus.PremiumRequired => controller.Problem(
                ProblemCodeDto.StreamingPremiumRequired,
                StatusCodes.Status409Conflict),
            StreamingStatus.NoActiveDevice => controller.Problem(
                ProblemCodeDto.StreamingNoActiveDevice,
                StatusCodes.Status409Conflict),
            StreamingStatus.NotFound => controller.Problem(
                ProblemCodeDto.StreamingItemNotFound,
                StatusCodes.Status404NotFound),
            StreamingStatus.Restricted => controller.Problem(
                ProblemCodeDto.StreamingRestricted,
                StatusCodes.Status409Conflict),
            StreamingStatus.RateLimited => controller.RateLimited(
                ProblemCodeDto.StreamingRateLimited,
                result.RetryAfter),
            _ => controller.Problem(
                ProblemCodeDto.StreamingServiceUnavailable,
                StatusCodes.Status503ServiceUnavailable),
        };
    }
}
