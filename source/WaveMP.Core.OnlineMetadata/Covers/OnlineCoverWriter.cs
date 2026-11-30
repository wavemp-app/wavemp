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
        LibraryCoverSaveResult result = await covers.SaveAsync(owner, picture, releaseId, cancellationToken);
        return result switch
        {
            { Storage: LibraryImageStorage.MediaFolder } => CoverSaveOutcome.MediaFolder,
            { Storage: LibraryImageStorage.DataFolder } => CoverSaveOutcome.DataFolder,
            _ => CoverSaveOutcome.NotSaved,
        };
    }
}
