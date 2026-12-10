using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace WaveMP.Service.Problems;

/// <summary>
/// Answers a request that the server cannot read (<see cref="BadHttpRequestException"/>), e.g. because the client
/// closed the request before its body arrived completely ("Unexpected end of request content"), with the status code
/// of the exception (usually 400, code <c>request.invalid</c>) instead of 500. The fault lies with the client, so the
/// exception is logged at the level Debug instead of as an error. A request whose abort the server has already noticed
/// is handled by the middleware of the exceptions itself and never gets here.
/// </summary>
public sealed class BadHttpRequestExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<BadHttpRequestExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        logger.LogDebug(
            badRequest,
            "The request could not be read; answered with {StatusCode}",
            badRequest.StatusCode);
        httpContext.Response.StatusCode = badRequest.StatusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = badRequest.StatusCode },
        });
    }
}
