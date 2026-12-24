using WaveMP.Core.OnlineMetadata.Clients;

namespace WaveMP.Core.CdRips.Metadata;

/// <summary>
/// The release and medium of the disc among the answer of the disc ID lookup of MusicBrainz, and its tags. A medium
/// that lists the disc ID comes before one that only has as many tracks (the fuzzy lookup by the table of contents);
/// among them an official release comes first, otherwise the order of MusicBrainz counts. A medium is only taken if
/// it has exactly as many tracks as the disc. Pure.
/// </summary>
public static class DiscReleaseChooser
{
    /// <summary>
    /// The MusicBrainz artist of the releases of various artists.
    /// </summary>
    public static readonly Guid VariousArtistsId = Guid.Parse("89ad4ac3-39f7-470e-963a-56509c546377");

    /// <summary>
    /// The release of the disc with its tags, or <c>null</c> if none fits.
    /// </summary>
    /// <param name="releases">The answer of the lookup.</param>
    /// <param name="discId">The disc ID of the disc.</param>
    /// <param name="trackNumbers">The numbers of the tracks of the disc in their order.</param>
    public static DiscChoice? Choose(
        IReadOnlyList<MusicBrainzDiscRelease> releases,
        string discId,
        IReadOnlyList<int> trackNumbers)
    {
        Candidate? best = releases
            .SelectMany((release, order) => release.Media.Select(medium => new Candidate(
                release,
                medium,
                order,
                medium.Discs.Any(disc => string.Equals(disc.Id, discId, StringComparison.Ordinal)))))
            .Where(candidate => candidate.Medium.Tracks.Count == trackNumbers.Count)
            .OrderByDescending(candidate => candidate.IsExact)
            .ThenByDescending(candidate => string.Equals(
                candidate.Release.Status,
                "Official",
                StringComparison.OrdinalIgnoreCase))
            .ThenBy(candidate => candidate.Order)
            .ThenBy(candidate => candidate.Medium.Position ?? int.MaxValue)
            .FirstOrDefault();
        return best is null
            ? null
            : new DiscChoice(best.Release, Map(best.Release, best.Medium, trackNumbers));
    }

    /// <summary>
    /// The text of an artist credit with its join phrases, the names and the MusicBrainz artists; <c>null</c> for an
    /// empty credit.
    /// </summary>
    public static DiscCredit? CreditOf(IReadOnlyList<MusicBrainzCredit> credit)
    {
        List<string> names = [.. credit.Select(part => part.Name ?? part.Artist?.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())];
        if (names.Count == 0)
        {
            return null;
        }

        string text = string.Concat(credit.Select(part => (part.Name ?? part.Artist?.Name) + part.JoinPhrase)).Trim();
        List<Guid> ids = [.. credit.Select(part => part.Artist?.Id ?? Guid.Empty).Where(id => id != Guid.Empty)];
        return new DiscCredit(text, names, ids.Count == names.Count ? ids : []);
    }

    private static DiscMetadata Map(
        MusicBrainzDiscRelease release,
        MusicBrainzDiscMedium medium,
        IReadOnlyList<int> trackNumbers)
    {
        DiscCredit? albumArtist = CreditOf(release.ArtistCredit);
        List<MusicBrainzDiscTrack> ordered = [.. medium.Tracks
            .Select((track, index) => (track, index))
            .OrderBy(entry => entry.track.Position ?? entry.index + 1)
            .Select(entry => entry.track)];
        Dictionary<int, DiscTrackMetadata> tracks = [];
        for (int index = 0; index < trackNumbers.Count; index++)
        {
            MusicBrainzDiscTrack track = ordered[index];
            DiscCredit? artist = CreditOf(track.ArtistCredit)
                ?? (track.Recording is { } recording ? CreditOf(recording.ArtistCredit) : null)
                ?? albumArtist;
            tracks[trackNumbers[index]] = new DiscTrackMetadata(
                trackNumbers[index],
                Text(track.Title) ?? Text(track.Recording?.Title),
                artist,
                track.Recording?.Id is { } recordingId && recordingId != Guid.Empty ? recordingId : null,
                track.Id != Guid.Empty ? track.Id : null);
        }

        bool several = release.Media.Count > 1;
        return new DiscMetadata(
            Text(release.Title),
            albumArtist,
            Text(release.Date),
            several ? medium.Position : null,
            several ? release.Media.Count : null,
            release.Id,
            albumArtist?.MusicBrainzIds.Contains(VariousArtistsId) == true,
            tracks);
    }

    private sealed record Candidate(
        MusicBrainzDiscRelease Release,
        MusicBrainzDiscMedium Medium,
        int Order,
        bool IsExact);

    private static string? Text(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

/// <summary>
/// The release of a disc and its tags.
/// </summary>
public sealed record DiscChoice(MusicBrainzDiscRelease Release, DiscMetadata Metadata);
