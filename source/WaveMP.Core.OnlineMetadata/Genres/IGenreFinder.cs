using WaveMP.Data.Projections;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Looks up the genre of one track online, in this order: identify the recording at MusicBrainz (its MusicBrainz id
/// from the tags, otherwise a certain search by artist and title, otherwise an AcoustID fingerprint of the audio file
/// if a key of AcoustID is set and <c>fpcalc</c> is there); the genres of the recording, then of its release group,
/// then of its artist at MusicBrainz; the top tags of the track, then of the artist at Last.fm (with the API key of
/// the Last.fm API account), filtered to the genres of MusicBrainz; the style or genre of the release at Discogs (only
/// with a token). Placeholder genres such as "Music" are never proposed. The answers about release groups, artists
/// and the list of genres are kept in the database and reused.
/// </summary>
public interface IGenreFinder
{
    Task<GenreFinding> FindAsync(GenreLookupTrackRow track, CancellationToken cancellationToken = default);
}
