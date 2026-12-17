namespace WaveMP.Core.Trash.Options;

/// <summary>
/// Settings of the trash that are not meant for the user interface (configuration section <c>Trash</c>, e.g.
/// <c>Trash__StartupDelay</c>). How long files stay in the trash is a setting of the admin
/// (<see cref="Settings.Groups.TrashSettings"/>).
/// </summary>
public sealed class TrashOptions
{
    public const string SectionName = "Trash";

    /// <summary>
    /// Time from the start of the service to the first clean-up of the trash.
    /// </summary>
    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Time between two clean-ups of the trash.
    /// </summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);
}
