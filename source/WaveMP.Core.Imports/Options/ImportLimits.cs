namespace WaveMP.Core.Imports.Options;

/// <summary>
/// Fixed limits of the uploads, so the request limits of the host can name them.
/// </summary>
public static class ImportLimits
{
    /// <summary>
    /// Largest request of an upload as multipart form (all its files together): 1 GiB. Larger files, such as long
    /// videos, go through the upload in parts.
    /// </summary>
    public const long MaxMultipartBytes = 1L * 1024 * 1024 * 1024;

    /// <summary>
    /// Largest part of an upload in parts: 64 MiB.
    /// </summary>
    public const long MaxChunkBytes = 64L * 1024 * 1024;

    /// <summary>
    /// Most files of one upload as multipart form.
    /// </summary>
    public const int MaxFilesPerRequest = 100;

    /// <summary>
    /// Longest name of an imported file in characters.
    /// </summary>
    public const int MaxFileNameLength = 255;
}
