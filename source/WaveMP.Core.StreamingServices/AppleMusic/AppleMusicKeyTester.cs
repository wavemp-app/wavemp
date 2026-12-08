using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Tests the MusicKit key of the server: signs a developer token and asks the Apple Music API for a storefront with
/// it. A key that cannot be read or a token Apple refuses counts as rejected.
/// </summary>
internal sealed class AppleMusicKeyTester(
    HttpClient http,
    TimeProvider timeProvider,
    ILogger<AppleMusicKeyTester> logger) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.AppleMusic;

    public async Task<ServiceKeyTestResult> TestAsync(
        ServiceKeyValues values,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (AppleMusicDeveloperTokens.KeyOf(values) is not { } key
            || AppleMusicTokenSigner.Sign(key, now, now.AddMinutes(10)) is not { } token)
        {
            return ServiceKeyTestResult.Rejected;
        }

        using HttpRequestMessage request = new(HttpMethod.Get, AppleMusicEndpoints.TestRequest);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return ServiceKeyTestResult.Working;
            }

            logger.LogInformation("Apple Music answered the test of the key with {Status}", (int)response.StatusCode);
            return response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? ServiceKeyTestResult.Rejected
                : ServiceKeyTestResult.Unavailable;
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Apple Music cannot be reached for the test of the key");
            return ServiceKeyTestResult.Unavailable;
        }
    }
}
