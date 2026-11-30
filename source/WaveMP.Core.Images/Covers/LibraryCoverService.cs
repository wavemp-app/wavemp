using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Placements;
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
        ImageNormalizeResult normalized = await normalizer.NormalizeAsync(
            picture,
            options.Value.MaxSize,
            cancellationToken: cancellationToken);
        return normalized.Status switch
        {
            ImageNormalizeStatus.Normalized =>
                await SaveAsync(owner, normalized.Content!, releaseId, cancellationToken),
            ImageNormalizeStatus.UnsupportedFormat =>
                LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.UnsupportedFormat),
            ImageNormalizeStatus.Unreadable => LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.Unreadable),
            _ => LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.Unavailable),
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
                PictureWriteResult written = await pictures.WriteAsync(
                    places[0],
                    picture,
                    PictureWriteMode.ReplaceExisting,
                    CancellationToken.None);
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
