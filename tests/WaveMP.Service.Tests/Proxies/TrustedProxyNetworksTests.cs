using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WaveMP.Service.Extensions;
using WaveMP.Service.Proxies;
using IPNetwork = System.Net.IPNetwork;

namespace WaveMP.Service.Tests.Proxies;

/// <summary>
/// The trusted reverse proxies of the setting ReverseProxy__TrustedProxies: addresses and networks, separated by
/// commas, semicolons or spaces; anything else stops the start of the service.
/// </summary>
[TestFixture]
public class TrustedProxyNetworksTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void TryParse_Nothing_HasNoNetworks(string? value)
    {
        TrustedProxyNetworks.TryParse(value, out IReadOnlyList<IPNetwork>? networks).Should().BeTrue();

        networks.Should().BeEmpty();
    }

    [Test]
    public void TryParse_AddressesAndNetworks_ReadsEveryEntry()
    {
        TrustedProxyNetworks.TryParse(
            "172.18.0.5, 10.0.0.0/8;fd00::/8  2001:db8::1",
            out IReadOnlyList<IPNetwork>? networks).Should().BeTrue();

        networks.Should().Equal(
            IPNetwork.Parse("172.18.0.5/32"),
            IPNetwork.Parse("10.0.0.0/8"),
            IPNetwork.Parse("fd00::/8"),
            IPNetwork.Parse("2001:db8::1/128"));
    }

    [TestCase("proxy.local")]
    [TestCase("10")]
    [TestCase("10.0.0")]
    [TestCase("10.0.0.0/33")]
    [TestCase("172.18.0.0/16, nginx")]
    public void TryParse_EntryThatIsNoAddressOrNetwork_Fails(string value)
    {
        TrustedProxyNetworks.TryParse(value, out _).Should().BeFalse();
    }

    [Test]
    public void ForwardedHeaders_TrustOnlyTheConfiguredProxiesAndTakeOnlyTheAddress()
    {
        using ServiceProvider services = CreateServices("172.18.0.0/16");

        ForwardedHeadersOptions options = services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        options.ForwardedHeaders.Should().Be(ForwardedHeaders.XForwardedFor);
        options.ForwardLimit.Should().BeNull();
        UntrustedProxyWarningMiddleware.IsTrusted(options, IPAddress.Parse("172.18.0.5")).Should().BeTrue();
        UntrustedProxyWarningMiddleware.IsTrusted(options, IPAddress.Parse("::ffff:172.18.0.5")).Should().BeTrue();
        UntrustedProxyWarningMiddleware.IsTrusted(options, IPAddress.Loopback).Should().BeTrue();
        UntrustedProxyWarningMiddleware.IsTrusted(options, IPAddress.Parse("172.19.0.5")).Should().BeFalse();
        UntrustedProxyWarningMiddleware.IsTrusted(options, IPAddress.Parse("203.0.113.7")).Should().BeFalse();
    }

    [Test]
    public void Options_InvalidTrustedProxies_FailValidation()
    {
        using ServiceProvider services = CreateServices("nginx");

        Action resolve = () => _ = services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value;

        resolve.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().ContainSingle().Which.Should().Contain("ReverseProxy:TrustedProxies");
    }

    private static ServiceProvider CreateServices(string trustedProxies)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ReverseProxy:TrustedProxies"] = trustedProxies,
            })
            .Build();
        return new ServiceCollection()
            .AddSingleton(configuration)
            .AddWaveMpReverseProxy()
            .BuildServiceProvider();
    }
}
