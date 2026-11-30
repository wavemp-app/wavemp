using Microsoft.Extensions.Logging;
using WaveMP.Core.Scanning.Scans;

namespace WaveMP.Core.Images.Files;

/// <summary>
/// Reads a folder of the media folder again after WaveMP wrote a picture into it, so the library knows the picture at
/// once. If that fails, the next scan finds it.
/// </summary>
internal static class PictureFolderRefresh
{
    public static async Task<bool> RunAsync(
        ILibraryScanner scanner,
        ILogger logger,
        PictureTarget target,
        IReadOnlyCollection<string> changed)
    {
        try
        {
            await scanner.RefreshFolderAsync(target.SourceId, target.DirectoryPath, changed, CancellationToken.None);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folder {Folder} could not be read again after writing a picture; the next scan finds it",
                target.DirectoryPath);
            return false;
        }
    }
}
