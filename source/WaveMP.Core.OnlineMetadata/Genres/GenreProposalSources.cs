using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Rules about the sources of proposed genres.
/// </summary>
public static class GenreProposalSources
{
    /// <summary>
    /// The sources whose genres the setting "apply automatically" writes at once: the genres of the online services.
    /// Every other source, also one added later (e.g. an estimate of a language model), always waits for an admin.
    /// </summary>
    public static IReadOnlySet<GenreProposalSource> Automatic { get; } = new HashSet<GenreProposalSource>
    {
        GenreProposalSource.MusicBrainzRecording,
        GenreProposalSource.MusicBrainzReleaseGroup,
        GenreProposalSource.MusicBrainzArtist,
        GenreProposalSource.LastFmTrack,
        GenreProposalSource.LastFmArtist,
        GenreProposalSource.Discogs,
    };

    /// <summary>
    /// Whether a genre of the source may be applied without an admin.
    /// </summary>
    public static bool AppliesAutomatically(GenreProposalSource source)
    {
        return Automatic.Contains(source);
    }
}
