using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Authorizations;
using WaveMP.Core.StreamingServices.Tests.Fakes;

namespace WaveMP.Core.StreamingServices.Tests.Authorizations;

/// <summary>
/// The sign-ins the server remembers until their answer comes back: once, in time, for their profile and bounded.
/// </summary>
[TestFixture]
public class PendingAuthorizationsTests
{
    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(15);

    private readonly Guid _profile = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private ManualTimeProvider _clock = null!;
    private PendingAuthorizations _pending = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        _pending = new PendingAuthorizations(_clock, _lifetime);
    }

    [Test]
    public void TryTake_StartedSignIn_GivesItsVerifierOnlyOnce()
    {
        _pending.Add("nonce", _profile, "verifier");

        bool first = _pending.TryTake("nonce", _profile, out string? verifier);
        bool second = _pending.TryTake("nonce", _profile, out string? again);

        first.Should().BeTrue();
        verifier.Should().Be("verifier");
        second.Should().BeFalse();
        again.Should().BeNull();
    }

    [Test]
    public void TryTake_UnknownNonce_IsFalse()
    {
        _pending.TryTake("never-started", _profile, out _).Should().BeFalse();
    }

    [Test]
    public void TryTake_AfterTheLifetime_IsFalseButJustBeforeIsTrue()
    {
        _pending.Add("late", _profile, null);
        _pending.Add("in-time", _profile, null);

        _clock.Advance(_lifetime);
        bool inTime = _pending.TryTake("in-time", _profile, out _);
        _clock.Advance(TimeSpan.FromSeconds(1));
        bool late = _pending.TryTake("late", _profile, out _);

        inTime.Should().BeTrue();
        late.Should().BeFalse();
    }

    [Test]
    public void TryTake_OtherProfile_IsFalseAndLeavesTheSignInForItsProfile()
    {
        _pending.Add("nonce", _profile, "verifier");

        bool foreign = _pending.TryTake("nonce", _other, out _);
        bool own = _pending.TryTake("nonce", _profile, out _);

        foreign.Should().BeFalse();
        own.Should().BeTrue();
    }

    [Test]
    public void Add_MoreThanAProfileMayHave_ForgetsItsOldestOnly()
    {
        _pending.Add("of-other", _other, null);
        for (int index = 0; index <= PendingAuthorizations.MaxPerProfile; index++)
        {
            _pending.Add($"nonce-{index}", _profile, null);
        }

        _pending.Count.Should().Be(PendingAuthorizations.MaxPerProfile + 1);
        _pending.TryTake("nonce-0", _profile, out _).Should().BeFalse();
        _pending.TryTake("nonce-1", _profile, out _).Should().BeTrue();
        _pending.TryTake($"nonce-{PendingAuthorizations.MaxPerProfile}", _profile, out _).Should().BeTrue();
        _pending.TryTake("of-other", _other, out _).Should().BeTrue();
    }

    [Test]
    public void Add_MoreThanTheServerKeeps_ForgetsTheOldestOverall()
    {
        for (int index = 0; index <= PendingAuthorizations.MaxPending; index++)
        {
            _pending.Add($"nonce-{index}", Guid.NewGuid(), null);
        }

        _pending.Count.Should().Be(PendingAuthorizations.MaxPending);
    }

    [Test]
    public void Add_AfterTheLifetime_ForgetsTheExpiredSignIns()
    {
        _pending.Add("old", _profile, null);
        _clock.Advance(_lifetime + TimeSpan.FromSeconds(1));

        _pending.Add("new", _other, null);

        _pending.Count.Should().Be(1);
    }
}
