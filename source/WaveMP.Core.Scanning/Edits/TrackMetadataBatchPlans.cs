using WaveMP.Core.Metadata.Artists;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Metadata.Texts;

namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// The logic of the metadata editor of several tracks: which values a selection shares, which fields a change may
/// touch and what it changes in one track. A track gets only the fields whose value it does not have yet, so a field
/// the admin left alone, or a track that has the value already, stays as it is.
/// </summary>
internal static class TrackMetadataBatchPlans
{
    /// <summary>
    /// The values the tracks share, each field as different where at least two tracks differ.
    /// </summary>
    public static TrackMetadataSelection Share(IReadOnlyList<TrackMetadata> tracks)
    {
        return new TrackMetadataSelection(
            Shared(tracks, track => Artists(track.Artists), SameArtists),
            Shared(tracks, track => MetadataText.Normalize(track.Album), SameText),
            Shared(tracks, track => Names(track.AlbumArtists), SameNames),
            Shared(tracks, track => track.Year, (first, second) => first == second),
            Shared(tracks, track => track.DiscNumber, (first, second) => first == second),
            Shared(tracks, track => MetadataText.Normalize(track.Genre), SameText),
            Shared(tracks, track => MetadataText.Normalize(track.Mood), SameText));
    }

    /// <summary>
    /// The changes of several tracks without the fields that are never changed for several tracks at once: the
    /// title, the number of a track (see <see cref="TrackMetadataBatchRequest.NumberInSelectionOrder"/>), the counts
    /// and the single-text forms of the artists, which the lists of artists replace.
    /// </summary>
    public static TagChanges Restrict(TagChanges changes)
    {
        return new TagChanges
        {
            ArtistCredits = changes.ArtistCredits,
            Album = changes.Album,
            AlbumArtistCredits = changes.AlbumArtistCredits,
            Year = changes.Year,
            DiscNumber = changes.DiscNumber,
            Genre = changes.Genre,
            Mood = changes.Mood,
        };
    }

    /// <summary>
    /// The fields a request changes, in the order of <see cref="TrackMetadataBatchField"/>.
    /// </summary>
    public static IReadOnlyList<TrackMetadataBatchField> Requested(TagChanges changes, bool numbered, bool cover)
    {
        return Fields(changes, numbered, cover);
    }

    /// <summary>
    /// The changes for one track: the fields of the normalized changes whose value differs from the track, and with
    /// a number its number in the selection. Empty if the track has every value already.
    /// </summary>
    public static TagChanges PlanFor(TrackMetadata track, TagChanges normalized, int? number)
    {
        return new TagChanges
        {
            ArtistCredits = normalized.ArtistCredits is { } artists
                && !SameArtists(Artists(artists.Value), Artists(track.Artists))
                    ? artists
                    : null,
            Album = Differs(normalized.Album, track.Album),
            AlbumArtistCredits = normalized.AlbumArtistCredits is { } albumArtists
                && !SameNames(Names(albumArtists.Value), Names(track.AlbumArtists))
                    ? albumArtists
                    : null,
            Year = normalized.Year is { } year && year.Value != track.Year ? year : null,
            TrackNumber = number is { } value && value != track.TrackNumber ? new TagChange<int?>(value) : null,
            DiscNumber = normalized.DiscNumber is { } disc && disc.Value != track.DiscNumber ? disc : null,
            Genre = Differs(normalized.Genre, track.Genre),
            Mood = Differs(normalized.Mood, track.Mood),
        };
    }

    /// <summary>
    /// The fields of planned changes, in the order of <see cref="TrackMetadataBatchField"/>.
    /// </summary>
    public static IReadOnlyList<TrackMetadataBatchField> ChangedFields(TagChanges plan, bool cover = false)
    {
        return Fields(plan, plan.TrackNumber is not null, cover);
    }

    private static List<TrackMetadataBatchField> Fields(TagChanges changes, bool numbered, bool cover)
    {
        List<TrackMetadataBatchField> fields = [];
        Add(changes.ArtistCredits is not null, TrackMetadataBatchField.Artists);
        Add(changes.Album is not null, TrackMetadataBatchField.Album);
        Add(changes.AlbumArtistCredits is not null, TrackMetadataBatchField.AlbumArtists);
        Add(changes.Year is not null, TrackMetadataBatchField.Year);
        Add(numbered, TrackMetadataBatchField.TrackNumber);
        Add(changes.DiscNumber is not null, TrackMetadataBatchField.DiscNumber);
        Add(changes.Genre is not null, TrackMetadataBatchField.Genre);
        Add(changes.Mood is not null, TrackMetadataBatchField.Mood);
        Add(cover, TrackMetadataBatchField.Cover);
        return fields;

        void Add(bool present, TrackMetadataBatchField field)
        {
            if (present)
            {
                fields.Add(field);
            }
        }
    }

    private static SharedMetadataValue<T> Shared<T>(
        IReadOnlyList<TrackMetadata> tracks,
        Func<TrackMetadata, T?> value,
        Func<T?, T?, bool> same)
    {
        if (tracks.Count == 0)
        {
            return new SharedMetadataValue<T>(true, default);
        }

        T? first = value(tracks[0]);
        return tracks.Skip(1).All(track => same(first, value(track)))
            ? new SharedMetadataValue<T>(true, first)
            : SharedMetadataValue<T>.Different;
    }

    private static TagChange<string?>? Differs(TagChange<string?>? change, string? current)
    {
        return change is { } value && !SameText(value.Value, MetadataText.Normalize(current)) ? value : null;
    }

    /// <summary>
    /// The artists by their normalized names and roles, without other details such as MusicBrainz ids.
    /// </summary>
    private static IReadOnlyList<ArtistName> Artists(IReadOnlyList<ArtistName> artists)
    {
        return [.. artists
            .Select(artist => new ArtistName(MetadataText.Normalize(artist.Name) ?? "", artist.Role))
            .Where(artist => artist.Name.Length > 0)];
    }

    private static IReadOnlyList<string> Names(IReadOnlyList<string> names)
    {
        return [.. names.Select(MetadataText.Normalize).OfType<string>()];
    }

    private static bool SameArtists(IReadOnlyList<ArtistName>? first, IReadOnlyList<ArtistName>? second)
    {
        return first is not null && second is not null && first.SequenceEqual(second);
    }

    private static bool SameText(string? first, string? second)
    {
        return string.Equals(first, second, StringComparison.Ordinal);
    }

    private static bool SameNames(IReadOnlyList<string>? first, IReadOnlyList<string>? second)
    {
        return first is not null && second is not null && first.SequenceEqual(second, StringComparer.Ordinal);
    }
}
