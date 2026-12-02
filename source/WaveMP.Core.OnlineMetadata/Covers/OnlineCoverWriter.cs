using WaveMP.Core.Images.Covers;

namespace WaveMP.Core.OnlineMetadata.Covers;

internal sealed class OnlineCoverWriter(ILibraryCoverService covers) : IOnlineCoverWriter
{
    public async Task<CoverSaveOutcome> SaveAsync(
        CoverTarget target,
        byte[] picture,
        Guid releaseId,
        CancellationToken cancellationToken = default)
    {
        LibraryCoverOwner owner = target.AlbumId is { } albumId
            ? LibraryCoverOwner.Album(albumId)
            : LibraryCoverOwner.Track(target.TrackId!.Value);
        // Like every picture an admin adds, the front cover is decoded and written anew without its metadata.
        LibraryCoverSaveResult result = await covers.UploadAsync(owner, picture, releaseId, cancellationToken);
        return result switch
        {
            { Storage: LibraryImageStorage.MediaFolder } => CoverSaveOutcome.MediaFolder,
            { Storage: LibraryImageStorage.DataFolder } => CoverSaveOutcome.DataFolder,
            { Status: LibraryCoverSaveStatus.BackupFailed } => CoverSaveOutcome.BackupFailed,
            _ => CoverSaveOutcome.NotSaved,
        };
    }
}
