using System.Net;
using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Spotify;

namespace WaveMP.Core.StreamingServices.Tests.Spotify;

[TestFixture]
public class SpotifyApiClientTests
{
    [TestCase(HttpStatusCode.OK, null, SpotifyApiOutcome.Ok)]
    [TestCase(HttpStatusCode.NoContent, null, SpotifyApiOutcome.Ok)]
    [TestCase(HttpStatusCode.Unauthorized, null, SpotifyApiOutcome.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden, "PREMIUM_REQUIRED", SpotifyApiOutcome.PremiumRequired)]
    [TestCase(HttpStatusCode.Forbidden, "UNKNOWN", SpotifyApiOutcome.Forbidden)]
    [TestCase(HttpStatusCode.NotFound, "NO_ACTIVE_DEVICE", SpotifyApiOutcome.NoActiveDevice)]
    [TestCase(HttpStatusCode.NotFound, null, SpotifyApiOutcome.NotFound)]
    [TestCase(HttpStatusCode.TooManyRequests, null, SpotifyApiOutcome.RateLimited)]
    [TestCase(HttpStatusCode.BadRequest, null, SpotifyApiOutcome.Unavailable)]
    [TestCase(HttpStatusCode.BadGateway, null, SpotifyApiOutcome.Unavailable)]
    public void OutcomeOf_StatusAndReason_IsTheOutcome(
        HttpStatusCode status,
        string? reason,
        SpotifyApiOutcome expected)
    {
        SpotifyApiClient.OutcomeOf(status, reason).Should().Be(expected);
    }
}
