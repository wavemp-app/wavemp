namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// Why the radio chose a song: what weighed most for it. Clients show it translated ("Why this song").
/// </summary>
public enum RadioReason
{
    /// <summary>
    /// A song of the artist of the radio, or of an artist of its album or song.
    /// </summary>
    SameArtist,

    /// <summary>
    /// A song of an artist closely related to the radio: heard in the same sessions or kept in the same playlists as
    /// its songs, and of a close genre.
    /// </summary>
    RelatedArtist,

    /// <summary>
    /// A song of the genre of the radio.
    /// </summary>
    SameGenre,

    /// <summary>
    /// A song of a genre close to that of the radio.
    /// </summary>
    CloseGenre,

    /// <summary>
    /// A song of the mood of the radio.
    /// </summary>
    SameMood,

    /// <summary>
    /// A song kept in the same playlists of the profile as songs of the radio.
    /// </summary>
    SamePlaylist,

    /// <summary>
    /// A song the profile often heard in the same listening sessions as songs of the radio.
    /// </summary>
    OftenHeardTogether,

    /// <summary>
    /// One of the songs the profile plays most.
    /// </summary>
    OftenPlayed,

    /// <summary>
    /// Like the music the profile listens to: its artists, genres, moods and decades (the personal radio).
    /// </summary>
    YourTaste,

    /// <summary>
    /// Like the songs of the radio by its decade or mood, while nothing else connects them.
    /// </summary>
    Similar,

    /// <summary>
    /// A similar song the profile hardly knows yet, which keeps the radio fresh.
    /// </summary>
    Discovery,

    /// <summary>
    /// A song the radio played before: it had no other song left.
    /// </summary>
    PlayedEarlier,

    /// <summary>
    /// A song of unknown genre: the library has no closer song left for the radio.
    /// </summary>
    NoCloserSongs,
}

/// <summary>
/// A song a radio chose and why.
/// </summary>
public sealed record RadioPick(Guid TrackId, RadioReason Reason);
