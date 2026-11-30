using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Placements;

internal sealed class LibraryImageTargets(
    ILibraryImageRepository images,
    IOnlineMetadataRepository tracks,
    ISettingsSnapshot<LibrarySettings> librarySettings) : ILibraryImageTargets
{
    internal const string DefaultCoverName = "cover";
    internal const string DefaultArtistPictureName = "artist";

    public async Task<IReadOnlyList<PictureTarget>?> ForCoverAsync(
        LibraryCoverOwner owner,
        string extension,
        CancellationToken cancellationToken = default)
    {
        if (owner.TrackId is { } trackId)
        {
            return await tracks.FindTrackAsync(trackId, cancellationToken) is { } track
                ? [new PictureTarget(track.SourceId, track.DirectoryPath, track.BaseName, extension)]
                : null;
        }

        AlbumImageFoldersRow? album = await images.GetAlbumFoldersAsync(owner.AlbumId!.Value, cancellationToken);
        if (album is null)
        {
            return null;
        }

        if (LibraryImagePlaces.AlbumFolderOf(album.Folders) is not { } folder)
        {
            return [];
        }

        IReadOnlyList<AlbumFolder> albumsAtFolder =
            await images.ListAlbumFoldersAtAsync(folder.SourceId, folder.DirectoryPath, cancellationToken);
        string coverName = librarySettings.Current.AlbumCoverNames.FirstOrDefault() ?? DefaultCoverName;
        IReadOnlyList<string> names = LibraryImagePlaces.AlbumCoverNamesOf(
            album.AlbumId,
            album.Title,
            folder,
            albumsAtFolder,
            coverName);
        string? named = LibraryImagePlaces.AlbumFileNameOf(album.Title);
        return [.. names.Select(name => new PictureTarget(
            folder.SourceId,
            folder.DirectoryPath,
            name,
            extension,
            name == coverName && named is not null ? [named] : null))];
    }

    public async Task<PictureTarget?> ForArtistAsync(
        Guid artistId,
        string extension,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ArtistFolder> folders = await images.GetArtistFoldersAsync(artistId, cancellationToken);
        if (LibraryImagePlaces.ArtistFolderOf(folders) is not { } folder)
        {
            return null;
        }

        string name = librarySettings.Current.ArtistPictureNames.FirstOrDefault() ?? DefaultArtistPictureName;
        return new PictureTarget(folder.SourceId, folder.DirectoryPath, name, extension);
    }
}
