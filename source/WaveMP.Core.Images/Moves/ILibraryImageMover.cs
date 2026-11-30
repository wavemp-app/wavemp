namespace WaveMP.Core.Images.Moves;

/// <summary>
/// Moves the covers of albums and songs that are still kept in the data folder (covers of the online search and of
/// earlier versions, see <see cref="Data.Entities.OnlineCover"/>) next to the media files, by the rules of
/// <see cref="Placements.LibraryImagePlaces"/>. Runs on every start, so it finishes what an interrupted run left and
/// picks up covers whose folder became writable. Nothing is ever lost:
/// <list type="bullet">
/// <item>A file in the media folder is never replaced: if the name is taken, the next allowed name is tried (the name
/// after the album for an album in a folder of its own), otherwise the cover stays in the data folder.</item>
/// <item>The picture is copied unchanged (same bytes, the extension of its format), read back and compared.</item>
/// <item>The folder is read again, and only if the library then shows the new file where it showed the cover of the
/// data folder, the cover is removed from the data folder.</item>
/// <item>A picture that a run already wrote is recognized by its content, so a run that was interrupted is finished
/// without a second copy.</item>
/// </list>
/// </summary>
public interface ILibraryImageMover
{
    Task<LibraryImageMoveSummary> MoveAsync(CancellationToken cancellationToken = default);
}
