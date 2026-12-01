namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// How many radios of each kind are offered.
/// </summary>
public static class RadioStationLimits
{
    /// <summary>
    /// Most genres, moods and artists offered as radios, each.
    /// </summary>
    public const int MaxPerKind = 8;

    /// <summary>
    /// Newest plays of the profile that decide which genres, moods and artists it listens to most.
    /// </summary>
    public const int RecentPlays = 2000;
}
