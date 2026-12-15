using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Settings;

/// <summary>
/// Limits of the video settings of a user: the seconds a double click or double tap on a half of the video jumps.
/// </summary>
public static class VideoSettingsLimits
{
    /// <summary>
    /// The short jump in seconds.
    /// </summary>
    public const int SeekSecondsShort = 5;

    /// <summary>
    /// The jump of new users in seconds.
    /// </summary>
    public const int SeekSecondsDefault = UserSettings.DefaultVideoSeekSeconds;

    /// <summary>
    /// The long jump in seconds.
    /// </summary>
    public const int SeekSecondsLong = 15;

    /// <summary>
    /// The jumps a user can choose, in seconds.
    /// </summary>
    public static IReadOnlyList<int> SeekSeconds { get; } = [SeekSecondsShort, SeekSecondsDefault, SeekSecondsLong];

    public static bool IsValidSeek(int seconds)
    {
        return seconds is SeekSecondsShort or SeekSecondsDefault or SeekSecondsLong;
    }
}
