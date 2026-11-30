using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ArtistPictures.Pictures;

internal sealed class ArtistPictureFolders(
    IArtistPictureRepository repository,
    ILibraryImageTargets targets,
    IMediaFolderPictures pictures,
    IImageNormalizer normalizer,
    ILibraryScanner scanner,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    ILogger<ArtistPictureFolders> logger) : IArtistPictureFolders
{
    /// <summary>
    /// Largest width and height of a picture of an artist written into its folder.
    /// </summary>
    internal const int MaxSize = 2000;

    public async Task<ArtistPictureFolderStatus> UploadAsync(
        Guid artistId,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default)
    {
        if (LibraryImageExtensions.Of(ImageFormats.Jpeg, librarySettings.Current.ImageExtensions) is not { } extension
            || await targets.ForArtistAsync(artistId, extension, cancellationToken) is not { } target)
        {
            return ArtistPictureFolderStatus.NoPlace;
        }

        ImageNormalizeResult normalized = await normalizer.NormalizeAsync(
            picture,
            MaxSize,
            square: true,
            cancellationToken);
        switch (normalized.Status)
        {
            case ImageNormalizeStatus.UnsupportedFormat:
                return ArtistPictureFolderStatus.UnsupportedFormat;
            case ImageNormalizeStatus.Unreadable:
                return ArtistPictureFolderStatus.Unreadable;
            case ImageNormalizeStatus.Unavailable:
                return ArtistPictureFolderStatus.Unavailable;
        }

        PictureWriteResult written = await pictures.WriteAsync(
            target,
            normalized.Content!,
            PictureWriteMode.ReplaceExisting,
            CancellationToken.None);
        return await FinishAsync(artistId, target, written);
    }

    public async Task<ArtistPictureFolderStatus> MoveAsync(
        Guid artistId,
        byte[] picture,
        CancellationToken cancellationToken = default)
    {
        if (LibraryImageExtensions.Of(ImageFormats.Detect(picture), librarySettings.Current.ImageExtensions)
                is not { } extension
            || await targets.ForArtistAsync(artistId, extension, cancellationToken) is not { } target)
        {
            return ArtistPictureFolderStatus.NoPlace;
        }

        PictureWriteResult written = await pictures.WriteAsync(
            target,
            picture,
            PictureWriteMode.KeepExisting,
            cancellationToken);
        return await FinishAsync(artistId, target, written);
    }

    /// <summary>
    /// Reads the folder again and checks that the library shows the file as the picture of the artist.
    /// </summary>
    private async Task<ArtistPictureFolderStatus> FinishAsync(
        Guid artistId,
        PictureTarget target,
        PictureWriteResult written)
    {
        if (!written.IsInPlace)
        {
            logger.LogInformation(
                "The picture of the artist {ArtistId} is not written as {File}: {Status}",
                artistId,
                target.RelativePath,
                written.Status);
            return ArtistPictureFolderStatus.NoPlace;
        }

        IReadOnlyCollection<string> changed = written.ChangedPaths.Count > 0
            ? written.ChangedPaths
            : [target.RelativePath];
        try
        {
            await scanner.RefreshFolderAsync(target.SourceId, target.DirectoryPath, changed, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The folder {Folder} could not be read again", target.DirectoryPath);
        }

        ArtistPictureSources? sources = await repository.FindSourcesAsync(artistId, CancellationToken.None);
        if (sources?.LocalFile is not { } local
            || local.SourceId != target.SourceId
            || !string.Equals(local.RelativePath, target.RelativePath, StringComparison.Ordinal))
        {
            logger.LogWarning(
                "The picture of the artist {ArtistId} was written as {File}, but the library does not show it",
                artistId,
                target.RelativePath);
            return ArtistPictureFolderStatus.NoPlace;
        }

        logger.LogInformation("Picture of the artist {ArtistId} saved as {File}", artistId, target.RelativePath);
        return ArtistPictureFolderStatus.Written;
    }
}
