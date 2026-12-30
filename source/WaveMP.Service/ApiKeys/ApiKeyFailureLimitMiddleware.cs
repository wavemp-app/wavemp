using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Problems;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Refuses the requests with the header <see cref="ApiKeyDefaults.HeaderName"/> of a client that sent too many wrong
/// API keys (see <see cref="ApiKeyFailureLimiter"/>) before the authentication, so they cost no lookup in the
/// database: <c>429</c> with the code <see cref="ProblemCodeDto.ApiKeyTooManyFailures"/> and the rest of the wait in
/// <c>Retry-After</c>. Requests without the header, e.g. of the web app, are not affected, and neither are keys that
/// were valid recently (see <see cref="ApiKeyFailureLimiter.KeyMemory"/>), so a tool behind the same address as the
/// client that sent the wrong keys keeps working.
/// </summary>
public sealed class ApiKeyFailureLimitMiddleware(
    RequestDelegate next,
    ApiKeyFailureLimiter limiter,
    IProblemDetailsService problemDetails)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(ApiKeyDefaults.HeaderName, out StringValues values)
            || limiter.RetryAfter(
                context.Connection.RemoteIpAddress,
                ApiKeyAuthenticationHandler.PresentedKey(values)) is not { } wait)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers[HeaderNames.RetryAfter] =
            ControllerBaseExtensions.RetryAfterSeconds(wait).ToString(CultureInfo.InvariantCulture);
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Extensions = { [ProblemCodes.ExtensionName] = ProblemCodeDto.ApiKeyTooManyFailures },
            },
        });
    }
}
