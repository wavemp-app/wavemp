namespace WaveMP.Data.Entities;

/// <summary>
/// A song a profile wants in a playlist although the library has no file of it: an entry an import of a playlist
/// created for a song it did not find in the library, with the title, artists, album and duration it was imported with.
/// It has an id like every song and stays in its playlists at its positions (see <see cref="PlaylistEntry"/>), but it
/// is no <see cref="Track"/>: no list, search, statistic, random selection or playback of the library sees it. When a
/// scan finds a file of the song, the new track takes over the id of the wanted song and its entries (see
/// <see cref="Repositories.IWantedTrackRepository.AttachAsync"/>); a song of the library that the admin confirms as the
/// song, or that an edit makes match it, takes over its entries. A wanted song without entries is removed.
/// </summary>
public class WantedTrack
{
    /// <summary>
    /// Largest length of the title, the artists and the album; longer texts are cut by the import.
    /// </summary>
    public const int TextMaxLength = 512;

    /// <summary>
    /// Id of the wanted song; the track a scan creates for its file gets the same id.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The title as imported.
    /// </summary>
    public required string Title { get; set; }

    /// <summary>
    /// The artists as imported, as one text (e.g. "Bob Sinclar feat. K.Flay"); <c>null</c> if unknown. Only shown and
    /// used to find the song in the library, never a reference to an artist.
    /// </summary>
    public string? Artist { get; set; }

    /// <summary>
    /// The album as imported; <c>null</c> if unknown. Only shown and used to find the song in the library.
    /// </summary>
    public string? Album { get; set; }

    /// <summary>
    /// The duration as imported; <c>null</c> if unknown.
    /// </summary>
    public TimeSpan? Duration { get; set; }

    /// <summary>
    /// The normalized title (see <see cref="Texts.NameKeys"/>) the song is found by; empty for a title without content.
    /// Never shown.
    /// </summary>
    public required string TitleKey { get; set; }

    /// <summary>
    /// The normalized name of the first artist (see <see cref="Texts.NameKeys"/>); <c>null</c> without artist. Never
    /// shown.
    /// </summary>
    public string? ArtistKey { get; set; }

    /// <summary>
    /// When the song was wanted for the first time.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the admin marked the song as "will not be added"; <c>null</c> while it is wanted. It stays in its
    /// playlists, and a file found later is still attached.
    /// </summary>
    public DateTimeOffset? DeclinedAt { get; set; }

    /// <summary>
    /// The profile that marked the song as "will not be added"; <c>null</c> otherwise or after the profile was deleted.
    /// </summary>
    public Guid? DeclinedByUserId { get; set; }

    public User? DeclinedBy { get; set; }

    /// <summary>
    /// The possible matches of the song in the library that the admin decides on.
    /// </summary>
    public ICollection<WantedTrackMatch> Matches { get; set; } = [];
}
