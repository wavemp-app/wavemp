using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Moves;

internal sealed class LibraryImageMover(
    ILibraryImageRepository images,
    IOnlineCoverFiles dataFiles,
    ILibraryImageTargets targets,
    IMediaFolderPictures pictures,
    ICoverService covers,
    ILibraryScanner scanner,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    ILogger<LibraryImageMover> logger) : ILibraryImageMover
{
    public async Task<LibraryImageMoveSummary> MoveAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<StoredCoverRow> stored = await images.ListStoredCoversAsync(cancellationToken);
        int moved = 0;
        foreach (StoredCoverRow cover in stored)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await MoveAsync(cover, cancellationToken))
            {
                moved++;
            }
        }

        if (stored.Count > 0)
        {
            logger.LogInformation(
                "Moved {Moved} of {Count} covers from the data folder next to the media files; {Kept} stay in the "
                + "data folder",
                moved,
                stored.Count,
                stored.Count - moved);
        }

        return new LibraryImageMoveSummary(moved, stored.Count - moved);
    }

    private async Task<bool> MoveAsync(StoredCoverRow cover, CancellationToken cancellationToken)
    {
        string owner = cover.AlbumId is { } albumId ? $"album {albumId}" : $"song {cover.TrackId}";
        if (dataFiles.GetFullPath(cover.FileName) is not { } path || !File.Exists(path))
        {
            logger.LogWarning("The cover of the {Owner} is missing in the data folder ({File})", owner, cover.FileName);
            return false;
        }

        byte[] picture = await File.ReadAllBytesAsync(path, cancellationToken);
        string? extension = LibraryImageExtensions.Of(
            ImageFormats.Detect(picture),
            librarySettings.Current.ImageExtensions);
        if (extension is null)
        {
            logger.LogInformation(
                "The cover of the {Owner} stays in the data folder: the library does not read its format",
                owner);
            return false;
        }

        LibraryCoverOwner coverOwner = new(cover.AlbumId, cover.AlbumId is null ? cover.TrackId : null);
        IReadOnlyList<PictureTarget>? places = await targets.ForCoverAsync(coverOwner, extension, cancellationToken);
        if (places is not { Count: > 0 })
        {
            logger.LogInformation(
                "The cover of the {Owner} stays in the data folder: there is no unambiguous place in the media folder",
                owner);
            return false;
        }

        foreach (PictureTarget place in places)
        {
            // An automatic move: a file in the media folder is never replaced.
            PictureWriteResult written = await pictures.AddAsync(place, picture, cancellationToken);
            switch (written.Status)
            {
                case PictureWriteStatus.NameTaken:
                    logger.LogInformation(
                        "The place {File} of the cover of the {Owner} is taken by another picture, which stays",
                        place.RelativePath,
                        owner);
                    continue;
                case PictureWriteStatus.Unavailable:
                    logger.LogInformation(
                        "The cover of the {Owner} stays in the data folder: {File} cannot be written",
                        owner,
                        place.RelativePath);
                    return false;
            }

            return await FinishAsync(cover, coverOwner, place, written, owner, cancellationToken);
        }

        logger.LogInformation(
            "The cover of the {Owner} stays in the data folder: every place in the media folder is taken",
            owner);
        return false;
    }

    /// <summary>
    /// Reads the folder again and removes the cover from the data folder once the library shows the new file in its
    /// place.
    /// </summary>
    private async Task<bool> FinishAsync(
        StoredCoverRow cover,
        LibraryCoverOwner coverOwner,
        PictureTarget place,
        PictureWriteResult written,
        string owner,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> changed = written.ChangedPaths.Count > 0
            ? written.ChangedPaths
            : [place.RelativePath];
        await PictureFolderRefresh.RunAsync(scanner, logger, place, changed);
        CoverCandidates candidates = coverOwner.AlbumId is { } albumId
            ? await covers.GetAlbumCandidatesAsync(albumId, cancellationToken)
            : await covers.GetTrackOwnCandidatesAsync(coverOwner.TrackId!.Value, cancellationToken);
        if (!TakesThePlace(candidates.Ordered, place))
        {
            logger.LogWarning(
                "The cover of the {Owner} was written as {File}, but the library does not show it in place of the "
                + "cover of the data folder; both are kept",
                owner,
                place.RelativePath);
            return false;
        }

        if (await images.RemoveStoredCoverAsync(cover.Id, cover.FileName, cancellationToken))
        {
            dataFiles.Delete(cover.FileName);
        }

        logger.LogInformation(
            "The cover of the {Owner} moved from the data folder to {File}",
            owner,
            place.RelativePath);
        return true;
    }

    /// <summary>
    /// Whether the file takes the place of the cover of the data folder in the order of the covers of the album or the
    /// own covers of the song once that one is gone, so the album or song keeps the same picture.
    /// </summary>
    internal static bool TakesThePlace(IReadOnlyList<CoverCandidateRow> ordered, PictureTarget place)
    {
        int index = -1;
        for (int position = 0; position < ordered.Count; position++)
        {
            if (ordered[position].Source == CoverSource.Online)
            {
                index = position;
                break;
            }
        }

        CoverCandidateRow[] rest = [.. ordered.Where(candidate => candidate.Source != CoverSource.Online)];
        return index >= 0
            && index < rest.Length
            && rest[index].Source == CoverSource.File
            && rest[index].SourceId == place.SourceId
            && string.Equals(rest[index].RelativePath, place.RelativePath, StringComparison.Ordinal);
    }
}
