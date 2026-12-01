using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Tracks;

/// <summary>
/// The tracks of the library, their files and the genres and years of the tracks.
/// </summary>
public interface ITrackService
{
    Task<Page<TrackRow>> ListAsync(TrackListRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// A random selection of songs for the profile ("shuffle all songs"), in the order they were drawn: only songs with
    /// an audio file, never a song with the thumbs down of the profile, songs with 4 or 5 stars and favorites more
    /// often, songs with 1 or 2 stars less often (see <see cref="RandomSelection"/>).
    /// </summary>
    Task<Page<TrackRow>> ListRandomAsync(RandomTrackQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// The track with the favorite and rating of the profile <paramref name="userId"/>.
    /// </summary>
    Task<TrackRow?> GetAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// The files of a track; <c>null</c> if the track does not exist.
    /// </summary>
    Task<Page<MediaFile>?> ListFilesAsync(
        Guid trackId,
        TrackFileListRequest request,
        CancellationToken cancellationToken = default);

    Task<Page<GenreRow>> ListGenresAsync(GenreListRequest request, CancellationToken cancellationToken = default);

    Task<Page<MoodRow>> ListMoodsAsync(MoodListRequest request, CancellationToken cancellationToken = default);

    Task<Page<YearRow>> ListYearsAsync(YearListRequest request, CancellationToken cancellationToken = default);
}
