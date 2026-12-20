namespace WaveMP.Core.Cleanup.Options;

/// <summary>
/// Settings of the clean-up of the library that are not meant for the user interface (configuration section
/// <c>Cleanup</c>, e.g. <c>Cleanup__BusyWait</c>).
/// </summary>
public sealed class LibraryCleanupOptions
{
    public const string SectionName = "Cleanup";

    /// <summary>
    /// How long a removal waits for a scan or an organize run that works on the media folders before it gives up.
    /// </summary>
    public TimeSpan BusyWait { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the files of the last overview are kept for its pages before the folders are looked at again.
    /// </summary>
    public TimeSpan PreviewLifetime { get; set; } = TimeSpan.FromMinutes(10);
}
