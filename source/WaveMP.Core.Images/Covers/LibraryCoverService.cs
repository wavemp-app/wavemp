using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Images.Versions;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Covers;

internal sealed class LibraryCoverService(
    IImageNormalizer normalizer,
    ILibraryImageTargets targets,
    IMediaFolderPictures pictures,
    IPictureVersions versions,
    IOnlineMetadataRepository repository,
    IOnlineCoverFiles dataFiles,
    ILibraryScanner scanner,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IOptions<LibraryImageOptions> options,
    TimeProvider timeProvider,
    ILogger<LibraryCoverService> logger) : ILibraryCoverService
{
    public async Task<LibraryCoverSaveResult> UploadAsync(
        LibraryCoverOwner owner,
        ReadOnlyMemory<byte> picture,
        Guid? releaseId = null,
        CancellationToken cancellationToken = default)
    {
        LibraryCoverPicture prepared = await PrepareAsync(picture, cancellationToken);
        return prepared.IsReady
            ? await SaveAsync(owner, prepared.Content, releaseId, cancellationToken)
            : LibraryCoverSaveResult.Failed(prepared.Failure ?? LibraryCoverSaveStatus.Unavailable);
    }

    public async Task<LibraryCoverPicture> PrepareAsync(
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default)
    {
        ImageNormalizeResult normalized = await normalizer.NormalizeAsync(
            picture,
            options.Value.MaxSize,
            cancellationToken: cancellationToken);
        return normalized.Status switch
        {
            ImageNormalizeStatus.Normalized => new LibraryCoverPicture(normalized.Content!),
            ImageNormalizeStatus.UnsupportedFormat =>
                new LibraryCoverPicture(null, LibraryCoverSaveStatus.UnsupportedFormat),
            ImageNormalizeStatus.Unreadable => new LibraryCoverPicture(null, LibraryCoverSaveStatus.Unreadable),
            _ => new LibraryCoverPicture(null, LibraryCoverSaveStatus.Unavailable),
        };
    }

    public async Task<LibraryCoverSaveResult> SaveAsync(
        LibraryCoverOwner owner,
        byte[] picture,
        Guid? releaseId,
        CancellationToken cancellationToken = default)
    {
        string? contentType = ImageFormats.Detect(picture);
        if (contentType is null)
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.UnsupportedFormat);
        }

        // A type the library does not read is kept in the data folder, where WaveMP shows it itself.
        if (LibraryImageExtensions.Of(contentType, librarySettings.Current.ImageExtensions) is { } extension)
        {
            IReadOnlyList<PictureTarget>? places = await targets.ForCoverAsync(owner, extension, cancellationToken);
            if (places is null)
            {
                return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NotFound);
            }

            if (places.Count > 0)
            {
                // An explicit replacement by the admin: the one path that may replace a picture in the media folder.
                PictureWriteResult written = await pictures.ReplaceAsync(places[0], picture, CancellationToken.None);
                if (written.Status == PictureWriteStatus.BackupFailed)
                {
                    // Nothing changed; the cover is not kept elsewhere either, the admin learns why.
                    return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.BackupFailed);
                }

                if (written.IsInPlace)
                {
                    // The new picture is shown from the media folder; a cover kept in the data folder would hide it.
                    if (await repository.RemoveOnlineCoverAsync(owner.AlbumId, owner.TrackId, CancellationToken.None)
                        is { } removed)
                    {
                        dataFiles.Delete(removed);
                    }

                    await PictureFolderRefresh.RunAsync(scanner, logger, places[0], written.ChangedPaths);
                    logger.LogInformation("Cover saved as {File}", places[0].RelativePath);
                    return LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder);
                }
            }
            else
            {
                logger.LogInformation(
                    "The album {AlbumId} has no unambiguous place for a cover in the media folder; it is kept in the "
                    + "data folder",
                    owner.AlbumId);
            }
        }

        return await SaveToDataFolderAsync(owner, picture, contentType, releaseId);
    }

    public async Task<LibraryCoverSaveResult> AddAsync(
        LibraryCoverOwner owner,
        byte[] picture,
        CancellationToken cancellationToken = default)
    {
        string? contentType = ImageFormats.Detect(picture);
        if (contentType is null)
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.UnsupportedFormat);
        }

        if (LibraryImageExtensions.Of(contentType, librarySettings.Current.ImageExtensions) is { } extension)
        {
            IReadOnlyList<PictureTarget>? places = await targets.ForCoverAsync(owner, extension, cancellationToken);
            if (places is null)
            {
                return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NotFound);
            }

            foreach (PictureTarget place in places)
            {
                // An automatic change: a file in the media folder is never replaced, and a picture with a fixed name
                // of the owner already is its one picture.
                PictureWriteResult written = await pictures.AddAsync(place, picture, cancellationToken);
                if (written.Status == PictureWriteStatus.NameTaken)
                {
                    return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NameTaken);
                }

                if (!written.IsInPlace)
                {
                    break;
                }

                IReadOnlyCollection<string> changed = written.ChangedPaths.Count > 0
                    ? written.ChangedPaths
                    : [place.RelativePath];
                await PictureFolderRefresh.RunAsync(scanner, logger, place, changed);
                logger.LogInformation("Picture added as {File}", place.RelativePath);
                return LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder);
            }
        }

        return await SaveToDataFolderAsync(owner, picture, contentType, releaseId: null);
    }

    public async Task<LibraryCoverSaveResult> RestoreAsync(
        LibraryCoverOwner owner,
        Guid versionId,
        CancellationToken cancellationToken = default)
    {
        PictureVersionRead read = await versions.ReadOfAsync(PictureOwner.Of(owner), versionId, cancellationToken);
        switch (read.Status)
        {
            case PictureVersionReadStatus.OwnerNotFound:
                return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NotFound);
            case PictureVersionReadStatus.NotFound:
                return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.VersionNotFound);
            case PictureVersionReadStatus.Damaged:
                return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.VersionDamaged);
        }

        logger.LogInformation("Restoring the earlier cover {VersionId}", versionId);
        return await SaveAsync(owner, read.Content!, releaseId: null, cancellationToken);
    }

    private async Task<LibraryCoverSaveResult> SaveToDataFolderAsync(
        LibraryCoverOwner owner,
        byte[] picture,
        string contentType,
        Guid? releaseId)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        string? fileName = dataFiles.FileNameOf(id, picture);
        if (fileName is null)
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.UnsupportedFormat);
        }

        if (!await dataFiles.SaveAsync(fileName, picture))
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.Unavailable);
        }

        (bool saved, string? replaced) = await repository.SetOnlineCoverAsync(
            new OnlineCover
            {
                Id = id,
                AlbumId = owner.AlbumId,
                TrackId = owner.AlbumId is null ? owner.TrackId : null,
                FileName = fileName,
                MimeType = contentType,
                Size = picture.LongLength,
                ReleaseId = releaseId,
                CreatedAt = now,
            },
            CancellationToken.None);
        if (replaced is not null)
        {
            dataFiles.Delete(replaced);
        }

        if (!saved)
        {
            dataFiles.Delete(fileName);
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NotFound);
        }

        logger.LogInformation("Cover kept in the data folder for {Owner}", owner.AlbumId ?? owner.TrackId);
        return LibraryCoverSaveResult.SavedIn(LibraryImageStorage.DataFolder);
    }
}
