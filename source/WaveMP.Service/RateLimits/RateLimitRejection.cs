using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Problems;

namespace WaveMP.Service.RateLimits;

/// <summary>
/// Answers a request over a rate limit (see <see cref="RateLimitPolicies"/>) with <c>429</c> as Problem Details with
/// the code <see cref="ProblemCodeDto.RequestTooManyRequests"/> and, as far as the limiter knows it, the rest of the
/// wait in <c>Retry-After</c> (whole seconds, rounded up).
/// </summary>
public static class RateLimitRejection
{
    public static async ValueTask WriteAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        HttpContext http = context.HttpContext;
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan wait))
        {
            http.Response.Headers.RetryAfter =
                ControllerBaseExtensions.RetryAfterSeconds(wait).ToString(CultureInfo.InvariantCulture);
        }

        IProblemDetailsService problemDetails = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Extensions = { [ProblemCodes.ExtensionName] = ProblemCodeDto.RequestTooManyRequests },
            },
        });
    }
}
