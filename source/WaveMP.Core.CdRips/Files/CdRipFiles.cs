using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.CdRips.Options;

namespace WaveMP.Core.CdRips.Files;

/// <summary>
/// The folder <c>cd-rips</c> of the data folder: every rip has a folder of its own named after its id, with the WAV
/// file of each track (<c>01.wav</c>), the FLAC file while it is encoded (<c>01.flac</c>) and the front cover of its
/// release (<c>cover</c>). The scan never sees it, since it lies outside the media folders.
/// </summary>
public sealed class CdRipFiles(IOptions<CdRipOptions> options, ILogger<CdRipFiles> logger)
{
    public string FolderOf(Guid ripId)
    {
        return Path.Combine(options.Value.StagingPath, ripId.ToString("N"));
    }

    public string WavePathOf(Guid ripId, int number)
    {
        return Path.Combine(FolderOf(ripId), Name(number) + ".wav");
    }

    /// <summary>
    /// A file of its own for an upload of the WAV file of a track, so uploads of the same track never write into each
    /// other; it becomes the WAV file once it is checked.
    /// </summary>
    public string UploadPathOf(Guid ripId, int number)
    {
        return Path.Combine(FolderOf(ripId), Name(number) + "." + Guid.NewGuid().ToString("N") + ".part");
    }

    public string FlacPathOf(Guid ripId, int number)
    {
        return Path.Combine(FolderOf(ripId), Name(number) + ".flac");
    }

    public string CoverPathOf(Guid ripId)
    {
        return Path.Combine(FolderOf(ripId), "cover");
    }

    /// <summary>
    /// Deletes a file; nothing happens if it is gone, and a failure is only logged.
    /// </summary>
    public void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The file {Path} of a ripped CD could not be deleted", path);
        }
    }

    /// <summary>
    /// Deletes the folder of a rip with everything in it; nothing happens if it is gone, and a failure is only logged.
    /// </summary>
    public void DeleteFolder(Guid ripId)
    {
        try
        {
            string folder = FolderOf(ripId);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The folder of the ripped CD {RipId} could not be deleted", ripId);
        }
    }

    private static string Name(int number)
    {
        return number.ToString("00", CultureInfo.InvariantCulture);
    }
}
