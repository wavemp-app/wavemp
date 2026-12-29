namespace WaveMP.Core.OnlineMetadata.Options;

/// <summary>
/// Technical settings of the lookup of missing genres (configuration section <c>GenreLookup</c>, e.g.
/// <c>GenreLookup__FpcalcPath</c>). Whether the lookup is on and whether its genres are applied at once are settings
/// the admin changes in the app.
/// </summary>
public sealed class GenreLookupOptions
{
    public const string SectionName = "GenreLookup";

    /// <summary>
    /// The program <c>fpcalc</c> of Chromaprint that makes the fingerprints for AcoustID. Without it, songs are not
    /// identified by their sound; the other steps of the lookup still run.
    /// </summary>
    public string FpcalcPath { get; set; } = "fpcalc";

    /// <summary>
    /// How much of the start of a song the fingerprint covers; AcoustID needs about two minutes.
    /// </summary>
    public TimeSpan FingerprintLength { get; set; } = TimeSpan.FromSeconds(120);

    /// <summary>
    /// How long making one fingerprint may take.
    /// </summary>
    public TimeSpan FingerprintTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// How long after a lookup that found nothing a song is looked up again.
    /// </summary>
    public TimeSpan LookUpAgainAfter { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// How long the answers of the services about release groups, artists and the list of genres are reused.
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// Time between two scheduled runs while the lookup is switched on.
    /// </summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromDays(1);

    /// <summary>
    /// Time from the start of the service to the first scheduled run.
    /// </summary>
    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Lowest score (0 to 100) of a result of the search of MusicBrainz that counts as certain; its title and artist
    /// must match as well.
    /// </summary>
    public int MinSearchScore { get; set; } = 90;

    /// <summary>
    /// Lowest score (0 to 1) of a match of AcoustID that is used.
    /// </summary>
    public double MinFingerprintScore { get; set; } = 0.8;

    /// <summary>
    /// Lowest weight (0 to 100) of a tag of Last.fm that is used; weaker tags are opinions of few listeners.
    /// </summary>
    public int MinTagCount { get; set; } = 10;
}
