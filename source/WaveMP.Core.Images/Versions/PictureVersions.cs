using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Versions;

internal sealed class PictureVersions(
    ILibraryImageTargets targets,
    IArtistPictureRepository artists,
    IReplacedPictureRepository repository,
    IReplacedPictureArchive archive,
    IMediaFileLocator locator,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    ILogger<PictureVersions> logger) : IPictureVersions
{
    /// <summary>
    /// Any extension of the library; only the folder and the names of the places matter.
    /// </summary>
    private const string PlaceExtension = "jpg";

    public async Task<IReadOnlyList<PictureVersion>?> ListAsync(
        PictureOwner owner,
        CancellationToken cancellationToken = default)
    {
        PicturePlace? place = await PlaceOfAsync(owner, cancellationToken);
        if (place is null)
        {
            return null;
        }

        if (place.Names.Count == 0)
        {
            return [];
        }

        List<ReplacedPicture> pictures = [.. (await repository.ListInFolderAsync(
                place.SourceId,
                place.DirectoryPath,
                cancellationToken))
            .Where(picture => place.Holds(picture.FileName) && archive.Exists(picture))];
        if (pictures.Count == 0)
        {
            return [];
        }

        HashSet<string> current = await CurrentHashesAsync(place, cancellationToken);
        return [.. pictures.Select(picture => new PictureVersion(
            picture.Id,
            picture.FileName,
            picture.ReplacedAt,
            picture.Size,
            current.Contains(picture.Sha256)))];
    }

    public async Task<PictureVersionContent?> ReadAsync(
        Guid versionId,
        CancellationToken cancellationToken = default)
    {
        if (await repository.FindAsync(versionId, cancellationToken) is not { } picture
            || await archive.ReadAsync(picture, cancellationToken) is not { } content)
        {
            return null;
        }

        return new PictureVersionContent(
            content,
            ImageFormats.Detect(content) ?? "application/octet-stream",
            picture.ReplacedAt);
    }

    public async Task<PictureVersionRead> ReadOfAsync(
        PictureOwner owner,
        Guid versionId,
        CancellationToken cancellationToken = default)
    {
        PicturePlace? place = await PlaceOfAsync(owner, cancellationToken);
        if (place is null)
        {
            return new PictureVersionRead(PictureVersionReadStatus.OwnerNotFound);
        }

        ReplacedPicture? picture = await repository.FindAsync(versionId, cancellationToken);
        if (picture is null
            || picture.SourceId != place.SourceId
            || !string.Equals(picture.DirectoryPath, place.DirectoryPath, StringComparison.Ordinal)
            || !place.Holds(picture.FileName)
            || !archive.Exists(picture))
        {
            return new PictureVersionRead(PictureVersionReadStatus.NotFound);
        }

        byte[]? content = await archive.ReadAsync(picture, cancellationToken);
        return content is null
            ? new PictureVersionRead(PictureVersionReadStatus.Damaged)
            : new PictureVersionRead(PictureVersionReadStatus.Found, content);
    }

    /// <summary>
    /// The folder and the names of the picture of the owner; no names if it has no place, <c>null</c> if the owner
    /// does not exist.
    /// </summary>
    private async Task<PicturePlace?> PlaceOfAsync(PictureOwner owner, CancellationToken cancellationToken)
    {
        if (owner.Kind == PictureOwnerKind.Artist)
        {
            if (await artists.FindSourcesAsync(owner.Id, cancellationToken) is null)
            {
                return null;
            }

            return await targets.ForArtistAsync(owner.Id, PlaceExtension, cancellationToken) is { } target
                ? new PicturePlace(target, [target.BaseName])
                : PicturePlace.None;
        }

        LibraryCoverOwner coverOwner = owner.Kind == PictureOwnerKind.Album
            ? LibraryCoverOwner.Album(owner.Id)
            : LibraryCoverOwner.Track(owner.Id);
        IReadOnlyList<PictureTarget>? places = await targets.ForCoverAsync(
            coverOwner,
            PlaceExtension,
            cancellationToken);
        if (places is null)
        {
            return null;
        }

        return places.Count == 0
            ? PicturePlace.None
            : new PicturePlace(
                places[0],
                [.. places.SelectMany(place => (place.CompetingBaseNames ?? []).Prepend(place.BaseName))]);
    }

    /// <summary>
    /// The SHA-256 of the pictures in the place right now.
    /// </summary>
    private async Task<HashSet<string>> CurrentHashesAsync(PicturePlace place, CancellationToken cancellationToken)
    {
        HashSet<string> hashes = new(StringComparer.Ordinal);
        if (!locator.TryGetFullPath(place.SourceId, place.RelativePathOf("x"), out string probe)
            || Path.GetDirectoryName(probe) is not { } folder
            || !Directory.Exists(folder))
        {
            return hashes;
        }

        IReadOnlyList<string> extensions = librarySettings.Current.ImageExtensions;
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                if (place.Holds(Path.GetFileName(file))
                    && extensions.Contains(Path.GetExtension(file).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
                {
                    hashes.Add(IReplacedPictureArchive.HashOf(await File.ReadAllBytesAsync(file, cancellationToken)));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(exception, "The pictures in {Folder} cannot be read", place.DirectoryPath);
        }

        return hashes;
    }

    private sealed record PicturePlace(Guid SourceId, string DirectoryPath, IReadOnlyList<string> Names)
    {
        public static PicturePlace None { get; } = new(Guid.Empty, string.Empty, []);

        public PicturePlace(PictureTarget target, IReadOnlyList<string> names)
            : this(target.SourceId, target.DirectoryPath, names)
        {
        }

        /// <summary>
        /// Whether a file of the folder has one of the names of the picture, without regard to case.
        /// </summary>
        public bool Holds(string fileName)
        {
            string baseName = Path.GetFileNameWithoutExtension(fileName);
            return Names.Contains(baseName, StringComparer.OrdinalIgnoreCase);
        }

        public string RelativePathOf(string fileName)
        {
            return DirectoryPath.Length == 0 ? fileName : DirectoryPath + "/" + fileName;
        }
    }
}
