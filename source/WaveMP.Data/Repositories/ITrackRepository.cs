using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads the tracks of the library, their files and the genres and years of the tracks, and sets the video offset of
/// tracks. Nothing is tracked.
/// </summary>
public interface ITrackRepository
{
    /// <summary>
    /// Lists the tracks sorted and filtered as requested; ties are sorted by id.
    /// </summary>
    Task<Page<TrackRow>> ListAsync(TrackListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of the track list need of every track of <see cref="ListAsync"/> with the same filters and
    /// sort order, without paging (offset and limit of the query do not apply): album, artist, genre and year of the
    /// track and the sort group of the text of the sort key (album artist, for tracks without album the artist of the
    /// track, for <see cref="TrackSortField.AlbumArtist"/>; album title, artist name, genre or title for
    /// <see cref="TrackSortField.Album"/>, <see cref="TrackSortField.Artist"/>, <see cref="TrackSortField.Genre"/> and
    /// <see cref="TrackSortField.Title"/>; none for the other keys). The list sorts by this sort group first, so each
    /// group of entries stays together.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        TrackListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same as <see cref="ListGroupKeysAsync(TrackListQuery, CancellationToken)"/> for the tracks with these ids
    /// in a list sorted by the key, in no particular order; ids of missing tracks are left out. Gives the entries of
    /// a page of the list their groups.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        TrackSortField sort,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of a list show of the genres with these ids, in no particular order; ids of missing genres are
    /// left out.
    /// </summary>
    Task<IReadOnlyList<GroupGenreRow>> ListGroupGenresAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A random selection of songs for the user, in the order they were drawn (see <see cref="RandomTrackQuery"/>).
    /// The total of the page counts every song the selection could have chosen.
    /// </summary>
    Task<Page<TrackRow>> ListRandomAsync(RandomTrackQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// The track with the favorite and rating of <paramref name="userId"/>.
    /// </summary>
    Task<TrackRow?> FindAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The tracks with these ids, in no particular order, with the favorites and ratings of <paramref name="userId"/>;
    /// ids of missing tracks are left out.
    /// </summary>
    Task<IReadOnlyList<TrackRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? userId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The file of the kind the track plays (its primary file of the kind), or <c>null</c> if the track does not
    /// exist. <see cref="TrackFileRow.File"/> is <c>null</c> if the track has no file of the kind.
    /// </summary>
    Task<TrackFileRow?> FindPrimaryFileAsync(
        Guid trackId,
        MediaFileKind kind,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the start and the end of the song in the primary file of the kind (audio or video) as the admin corrected
    /// them, in milliseconds of the file; <c>null</c> takes the value the song analysis found. Returns <c>false</c> if
    /// the track does not exist.
    /// </summary>
    Task<bool> SetManualSongSegmentAsync(
        Guid trackId,
        MediaFileKind kind,
        int? startMilliseconds,
        int? endMilliseconds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the files of a track: audio, video and its own pictures, also duplicates of lower quality.
    /// </summary>
    Task<Page<MediaFile>> ListFilesAsync(TrackFileListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the genres of the tracks; genres that differ only in case are one genre.
    /// </summary>
    Task<Page<GenreRow>> ListGenresAsync(GenreListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the moods of the tracks; moods with equal normalized names are one mood.
    /// </summary>
    Task<Page<MoodRow>> ListMoodsAsync(MoodListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of the genre list need of every genre of <see cref="ListGenresAsync"/> with the same filters
    /// and sort order, without paging: the genre and, for <see cref="GenreSortField.Name"/>, the sort group of its
    /// name (none for the other keys).
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGenreGroupKeysAsync(
        GenreListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The sort groups of the genres with these ids (see
    /// <see cref="ListGenreGroupKeysAsync(GenreListQuery, CancellationToken)"/> sorted by name), in no
    /// particular order; ids of missing genres are left out.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGenreGroupKeysAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of the mood list need of every mood of <see cref="ListMoodsAsync"/> with the same filters and
    /// sort order, without paging: the mood (as <see cref="GroupKeyRow.Id"/>) and, for
    /// <see cref="MoodSortField.Name"/>, the sort group of its name (none for the other keys).
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListMoodGroupKeysAsync(
        MoodListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The sort groups of the moods with these ids (see
    /// <see cref="ListMoodGroupKeysAsync(MoodListQuery, CancellationToken)"/> sorted by name), in no
    /// particular order; ids of missing moods are left out.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListMoodGroupKeysAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the years of the tracks.
    /// </summary>
    Task<Page<YearRow>> ListYearsAsync(YearListQuery query, CancellationToken cancellationToken = default);
}
