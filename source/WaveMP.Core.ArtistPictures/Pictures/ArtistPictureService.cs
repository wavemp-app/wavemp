using System.Globalization;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ArtistPictures.Stores;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Images.Versions;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ArtistPictures.Pictures;

internal sealed class ArtistPictureService(
    IArtistPictureRepository pictures,
    IArtistPictureStore store,
    IArtistPictureFolders folders,
    IPictureVersions versions,
    ICoverImageCache covers,
    TimeProvider timeProvider,
    ILogger<ArtistPictureService> logger) : IArtistPictureService
{
    internal const string ContentType = "image/webp";

    public async Task<CoverDeliveryResult> GetShownAsync(
        Guid artistId,
        int? size,
        CancellationToken cancellationToken = default)
    {
        ArtistPictureSources? sources = await pictures.FindSourcesAsync(artistId, cancellationToken);
        if (sources is null)
        {
            return CoverDeliveryResult.OwnerNotFound;
        }

        int requested = size ?? CoverSizes.Large;
        if (sources.LocalFile is { } local)
        {
            CoverDelivery? delivery = await covers.DeliverAsync([CandidateOf(local)], requested, cancellationToken);
            if (delivery is not null)
            {
                return CoverDeliveryResult.Found(delivery);
            }

            logger.LogDebug(
                "The picture in the folder of the artist {ArtistId} cannot be read; showing the next one",
                artistId);
        }

        foreach ((ArtistStoredPictureRow? stored, ArtistPictureKind kind) in
                 new[] { (sources.Uploaded, ArtistPictureKind.Uploaded), (sources.Online, ArtistPictureKind.Online) })
        {
            if (stored is not null && Open(artistId, stored, kind, requested) is { } delivery)
            {
                return CoverDeliveryResult.Found(delivery);
            }
        }

        return CoverDeliveryResult.NotFound;
    }

    public async Task<CoverDeliveryResult> GetStoredAsync(
        Guid artistId,
        ArtistPictureKind kind,
        int? size,
        CancellationToken cancellationToken = default)
    {
        ArtistPictureSources? sources = await pictures.FindSourcesAsync(artistId, cancellationToken);
        if (sources is null)
        {
            return CoverDeliveryResult.OwnerNotFound;
        }

        ArtistStoredPictureRow? stored = kind == ArtistPictureKind.Uploaded ? sources.Uploaded : sources.Online;
        return stored is not null && Open(artistId, stored, kind, size ?? CoverSizes.Large) is { } delivery
            ? CoverDeliveryResult.Found(delivery)
            : CoverDeliveryResult.NotFound;
    }

    public async Task<ArtistPictureUploadStatus> UploadAsync(
        Guid artistId,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (await pictures.FindSourcesAsync(artistId, cancellationToken) is null)
        {
            return ArtistPictureUploadStatus.ArtistNotFound;
        }

        using MemoryStream uploaded = new();
        await content.CopyToAsync(uploaded, cancellationToken);
        byte[] picture = uploaded.ToArray();

        // Next to the media files if the artist has a folder of its own that can be written, else in the data folder.
        switch (await folders.UploadAsync(artistId, picture, cancellationToken))
        {
            case ArtistPictureFolderStatus.Written:
                await RemoveAsync(artistId, ArtistPictureKind.Uploaded, CancellationToken.None);
                return ArtistPictureUploadStatus.Saved;
            case ArtistPictureFolderStatus.UnsupportedFormat:
                return ArtistPictureUploadStatus.UnsupportedFormat;
            case ArtistPictureFolderStatus.Unreadable:
                return ArtistPictureUploadStatus.Unreadable;
            case ArtistPictureFolderStatus.Unavailable:
                return ArtistPictureUploadStatus.Unavailable;
            case ArtistPictureFolderStatus.BackupFailed:
                return ArtistPictureUploadStatus.BackupFailed;
        }

        return await StoreAsync(artistId, picture, cancellationToken);
    }

    public async Task<ArtistPictureRestoreStatus> RestoreVersionAsync(
        Guid artistId,
        Guid versionId,
        CancellationToken cancellationToken = default)
    {
        PictureVersionRead read = await versions.ReadOfAsync(
            PictureOwner.Artist(artistId),
            versionId,
            cancellationToken);
        switch (read.Status)
        {
            case PictureVersionReadStatus.OwnerNotFound:
                return ArtistPictureRestoreStatus.ArtistNotFound;
            case PictureVersionReadStatus.NotFound:
                return ArtistPictureRestoreStatus.VersionNotFound;
            case PictureVersionReadStatus.Damaged:
                return ArtistPictureRestoreStatus.VersionDamaged;
        }

        logger.LogInformation(
            "Restoring the earlier picture {VersionId} of the artist {ArtistId}",
            versionId,
            artistId);
        return await folders.RestoreAsync(artistId, read.Content!, cancellationToken) switch
        {
            ArtistPictureFolderStatus.Written => ArtistPictureRestoreStatus.Restored,
            ArtistPictureFolderStatus.BackupFailed => ArtistPictureRestoreStatus.BackupFailed,
            _ => ArtistPictureRestoreStatus.Unavailable,
        };
    }

    public async Task<bool> RemoveAsync(
        Guid artistId,
        ArtistPictureKind kind,
        CancellationToken cancellationToken = default)
    {
        ArtistPictureRemoval? removal = await pictures.RemoveAsync(artistId, kind, cancellationToken);
        if (removal is null)
        {
            return false;
        }

        if (removal.RemovedPictureId is { } removed)
        {
            store.Delete(removed);
        }

        return true;
    }

    public async Task<int> MoveUploadedToFoldersAsync(CancellationToken cancellationToken = default)
    {
        int moved = 0;
        foreach (Guid artistId in await pictures.ListArtistIdsWithAsync(ArtistPictureKind.Uploaded, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A picture in the folder hides the uploaded one; writing it there would change the picture shown.
            ArtistPictureSources? sources = await pictures.FindSourcesAsync(artistId, cancellationToken);
            if (sources is not { LocalFile: null, Uploaded: { } uploaded })
            {
                continue;
            }

            byte[]? picture = await ReadStoredAsync(uploaded.Id, cancellationToken);
            if (picture is null)
            {
                logger.LogWarning("The uploaded picture of the artist {ArtistId} is missing", artistId);
                continue;
            }

            if (await folders.MoveAsync(artistId, picture, cancellationToken) == ArtistPictureFolderStatus.Written)
            {
                await RemoveAsync(artistId, ArtistPictureKind.Uploaded, CancellationToken.None);
                moved++;
            }
        }

        if (moved > 0)
        {
            logger.LogInformation("Moved {Count} uploaded artist pictures next to the media files", moved);
        }

        return moved;
    }

    private async Task<byte[]?> ReadStoredAsync(Guid pictureId, CancellationToken cancellationToken)
    {
        await using Stream? content = store.Open(pictureId, CoverSizes.SnapStored(int.MaxValue));
        if (content is null)
        {
            return null;
        }

        using MemoryStream copy = new();
        await content.CopyToAsync(copy, cancellationToken);
        return copy.ToArray();
    }

    private async Task<ArtistPictureUploadStatus> StoreAsync(
        Guid artistId,
        byte[] content,
        CancellationToken cancellationToken)
    {
        var pictureId = Guid.CreateVersion7();
        await using MemoryStream source = new(content, writable: false);
        ArtistPictureSaveResult saved = await store.SaveAsync(pictureId, source, cancellationToken);
        if (saved.Status != ArtistPictureSaveStatus.Saved)
        {
            return saved.Status switch
            {
                ArtistPictureSaveStatus.UnsupportedFormat => ArtistPictureUploadStatus.UnsupportedFormat,
                ArtistPictureSaveStatus.Unreadable => ArtistPictureUploadStatus.Unreadable,
                _ => ArtistPictureUploadStatus.Unavailable,
            };
        }

        ArtistPicture picture = new()
        {
            Id = pictureId,
            ArtistId = artistId,
            Kind = ArtistPictureKind.Uploaded,
            CreatedAt = TruncateToMicroseconds(timeProvider.GetUtcNow()),
            Width = saved.Width,
            Height = saved.Height,
        };
        ArtistPictureReplacement replacement;
        try
        {
            replacement = await pictures.ReplaceAsync(picture, CancellationToken.None);
        }
        catch
        {
            store.Delete(pictureId);
            throw;
        }

        foreach (Guid replaced in replacement.ReplacedPictureIds)
        {
            store.Delete(replaced);
        }

        if (!replacement.Saved)
        {
            // The artist was removed during the upload.
            store.Delete(pictureId);
            return ArtistPictureUploadStatus.ArtistNotFound;
        }

        return ArtistPictureUploadStatus.Saved;
    }

    public async Task RemoveOrphansAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> stored = store.ListPictureIds();
        if (stored.Count == 0)
        {
            return;
        }

        IReadOnlySet<Guid> existing = await pictures.ListExistingIdsAsync(stored, cancellationToken);
        foreach (Guid id in stored.Where(id => !existing.Contains(id)))
        {
            store.Delete(id);
        }
    }

    private CoverDelivery? Open(Guid artistId, ArtistStoredPictureRow stored, ArtistPictureKind kind, int size)
    {
        int snapped = CoverSizes.SnapStored(size);
        Stream? content = store.Open(stored.Id, snapped);
        if (content is null)
        {
            logger.LogWarning(
                "The {Kind} picture {PictureId} of the artist {ArtistId} is missing in its folder",
                kind,
                stored.Id,
                artistId);
            return null;
        }

        string version = kind == ArtistPictureKind.Uploaded
            ? ArtistPictureVersions.Uploaded(stored.Id)
            : ArtistPictureVersions.Online(stored.Id);
        return new CoverDelivery(
            content,
            ContentType,
            string.Create(CultureInfo.InvariantCulture, $"{version}-{snapped}"),
            stored.CreatedAt);
    }

    /// <summary>
    /// The picture file in the artist folder as a cover of the cache, so it is scaled and kept like the covers.
    /// </summary>
    private static CoverCandidateRow CandidateOf(ArtistLocalPictureRow local)
    {
        return new CoverCandidateRow(
            CoverId: local.MediaFileId,
            MediaFileId: local.MediaFileId,
            AlbumId: null,
            TrackId: null,
            TrackAlbumId: null,
            DiscNumber: null,
            TrackNumber: null,
            TrackTitle: null,
            IsPrimary: true,
            Source: CoverSource.File,
            SourceId: local.SourceId,
            RelativePath: local.RelativePath,
            MimeType: null,
            Size: local.Size,
            ModifiedAt: local.ModifiedAt);
    }

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
    {
        return new DateTimeOffset(value.UtcTicks - (value.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
    }
}
