using WaveMP.Data.Projections;

namespace WaveMP.Core.ArtistPictures.Pictures;

/// <summary>
/// What an artist shows: the picture file in its folder, otherwise the uploaded picture, otherwise the online picture
/// (both kept in the data folder when the artist has no folder of its own); without any of them the clients show their
/// placeholder.
/// </summary>
/// <param name="Kind">The shown source.</param>
/// <param name="Version">Version of the shown picture (see <see cref="ArtistPictureVersions"/>); <c>null</c> without
/// picture.</param>
public sealed record ArtistPictureView(ArtistPictureShownKind Kind, string? Version)
{
    public static ArtistPictureView None { get; } = new(ArtistPictureShownKind.None, null);

    /// <summary>
    /// The view of the pictures of an artist; <c>null</c> (pictures not read) shows nothing.
    /// </summary>
    public static ArtistPictureView Of(ArtistPictureRow? picture)
    {
        return picture switch
        {
            { LocalFileId: { } fileId, LocalModifiedAt: { } modifiedAt } => new ArtistPictureView(
                ArtistPictureShownKind.Local,
                ArtistPictureVersions.Local(fileId, modifiedAt)),
            { UploadedPictureId: { } uploadedId } => new ArtistPictureView(
                ArtistPictureShownKind.Uploaded,
                ArtistPictureVersions.Uploaded(uploadedId)),
            { OnlinePicture: { } online } => new ArtistPictureView(
                ArtistPictureShownKind.Online,
                ArtistPictureVersions.Online(online.Id)),
            _ => None,
        };
    }
}
