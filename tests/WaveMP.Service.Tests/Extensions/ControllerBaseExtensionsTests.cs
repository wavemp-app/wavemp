using AwesomeAssertions;
using WaveMP.Service.Extensions;

namespace WaveMP.Service.Tests.Extensions;

[TestFixture]
public class ControllerBaseExtensionsTests
{
    [TestCase(0.001, 1)]
    [TestCase(1, 1)]
    [TestCase(1.2, 2)]
    [TestCase(59.5, 60)]
    [TestCase(3600, 3600)]
    public void RetryAfterSeconds_Wait_IsWholeSecondsRoundedUp(double seconds, long expected)
    {
        long result = ControllerBaseExtensions.RetryAfterSeconds(TimeSpan.FromSeconds(seconds));

        result.Should().Be(expected);
    }
}
