using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Devices;
using WaveMP.Core.Devices.Playbacks;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Streaming.PlaybackStates;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Devices.Tests.Fakes;

/// <summary>
/// A coordinator with devices in memory, recorded messages, a library of known songs, profiles with their settings and
/// a clock the test moves.
/// </summary>
internal sealed class DeviceTestContext : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 11, 25, 20, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider _services;
    private readonly Dictionary<Guid, TrackRow> _library = [];
    private readonly Dictionary<Guid, User> _users = [];

    public DeviceTestContext()
    {
        Clock = new ManualClock(Start);
        Repository = new InMemoryDeviceRepository();
        Notifier = new RecordingNotifier();
        Tracks = Substitute.For<ITrackRepository>();
        Tracks.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IReadOnlyList<TrackRow>>([.. call.Arg<IReadOnlyCollection<Guid>>()
                .Where(_library.ContainsKey)
                .Select(id => _library[id])]));
        States = Substitute.For<IPlaybackStateService>();
        States.SaveAsync(Arg.Any<Guid>(), Arg.Any<SavePlaybackStateCommand>(), Arg.Any<CancellationToken>())
            .Returns(PlaybackStateSaveStatus.Saved);
        States.ResolveRadioAsync(Arg.Any<PlaybackRadio>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Resolve(call.Arg<PlaybackRadio>())));

        Users = Substitute.For<IUserRepository>();
        Users.FindAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_users.GetValueOrDefault(call.Arg<Guid>())));

        ServiceCollection services = new();
        services.AddScoped<IDeviceRepository>(_ => Repository);
        services.AddScoped(_ => Tracks);
        services.AddScoped(_ => States);
        _services = services.BuildServiceProvider();
        Coordinator = new DeviceCoordinator(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Notifier,
            Clock,
            NullLogger<DeviceCoordinator>.Instance);
        Service = new DeviceService(Repository, Coordinator);
        Themes = new DeviceThemeService(Repository, Users, Coordinator);
    }

    public ManualClock Clock { get; }

    public InMemoryDeviceRepository Repository { get; }

    public RecordingNotifier Notifier { get; }

    public ITrackRepository Tracks { get; }

    public IPlaybackStateService States { get; }

    /// <summary>
    /// The profiles added with <see cref="AddProfile"/>; other profiles do not exist.
    /// </summary>
    public IUserRepository Users { get; }

    /// <summary>
    /// The names of the genres, moods, artists, albums and songs radios start from, by their id.
    /// </summary>
    public Dictionary<Guid, string> RadioSeeds { get; } = [];

    public DeviceCoordinator Coordinator { get; }

    public DeviceService Service { get; }

    public DeviceThemeService Themes { get; }

    /// <summary>
    /// The version a new live state starts with.
    /// </summary>
    public static long InitialVersion => Start.ToUnixTimeMilliseconds();

    /// <summary>
    /// Adds a profile with the theme and returns its id.
    /// </summary>
    public Guid AddProfile(string themeId = "midnight", ThemeAppearance appearance = ThemeAppearance.System)
    {
        User user = new()
        {
            Id = Guid.NewGuid(),
            Name = "Listener",
            NormalizedName = "LISTENER",
            Initials = "L",
            Color = "#336699",
            Role = UserRole.User,
            IsBuiltIn = false,
            CreatedAt = Start,
        };
        user.Settings = new UserSettings { UserId = user.Id, ThemeId = themeId, ThemeAppearance = appearance };
        _users[user.Id] = user;
        return user.Id;
    }

    /// <summary>
    /// Adds a song to the library and returns its id.
    /// </summary>
    public Guid AddTrack(string title)
    {
        TrackRow track = new(
            Guid.NewGuid(),
            title,
            null,
            "Artist",
            null,
            "Album",
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            TimeSpan.FromMinutes(3),
            true,
            false,
            false,
            Start);
        _library[track.Id] = track;
        return track.Id;
    }

    /// <summary>
    /// Opens a connection of the profile and registers a device with it.
    /// </summary>
    public async Task<DeviceConnection> RegisterAsync(
        Guid userId,
        string deviceId,
        bool remoteControl = false,
        string? connectionId = null,
        Guid? sessionId = null)
    {
        DeviceConnection connection = new(
            userId,
            sessionId ?? Guid.NewGuid(),
            connectionId ?? $"connection-{deviceId}-{Guid.NewGuid():N}");
        RegisterResult result = await Coordinator.RegisterAsync(
            connection,
            new RegisterDeviceCommand(deviceId, $"Device {deviceId}", DeviceType.Desktop, remoteControl));
        if (!result.IsRegistered)
        {
            throw new InvalidOperationException("The device was not registered.");
        }

        return connection;
    }

    /// <summary>
    /// The device publishes that it plays the songs and claims playback.
    /// </summary>
    public Task<PublishResult> PlayAsync(
        DeviceConnection connection,
        IReadOnlyList<Guid> trackIds,
        int currentIndex = 0,
        int positionMilliseconds = 0,
        bool claim = true)
    {
        return Coordinator.PublishAsync(
            connection,
            new PublishPlaybackCommand(claim, Playback(trackIds, currentIndex, positionMilliseconds)));
    }

    /// <summary>
    /// A valid playing state with a queue of the songs.
    /// </summary>
    public static LivePlaybackInput Playback(
        IReadOnlyList<Guid> trackIds,
        int currentIndex = 0,
        int positionMilliseconds = 0)
    {
        return new LivePlaybackInput(
            LivePlaybackStatus.Playing,
            new LiveQueueInput([.. trackIds.Select(id => new PlaybackStateItem(id, false))], false, [], null),
            currentIndex,
            positionMilliseconds,
            180_000,
            RepeatMode.Off,
            0.8,
            false,
            false,
            false);
    }

    private PlayingRadio? Resolve(PlaybackRadio radio)
    {
        PlaybackRadio station = radio.Normalized();
        if (station.Kind == PlaybackRadioKind.Personal)
        {
            return new PlayingRadio(station, null);
        }

        return station.SeedId is { } seed && RadioSeeds.TryGetValue(seed, out string? name)
            ? new PlayingRadio(station, name)
            : null;
    }

    public void Dispose()
    {
        _services.Dispose();
    }
}
