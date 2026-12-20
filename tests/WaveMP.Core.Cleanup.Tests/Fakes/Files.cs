using WaveMP.Testing.Files;

namespace WaveMP.Core.Cleanup.Tests.Fakes;

/// <summary>
/// Writes the files of a test.
/// </summary>
internal static class Files
{
    /// <summary>
    /// Writes a file with the number of bytes (and its folders) and returns its absolute path.
    /// </summary>
    public static string Write(this TemporaryDirectory directory, string relativePath, int size = 1)
    {
        string path = directory.Combine(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[size]);
        return path;
    }

    /// <summary>
    /// Writes a file that was last changed two hours ago, older than the limit of unfinished files.
    /// </summary>
    public static string WriteOld(this TemporaryDirectory directory, string relativePath, int size = 1)
    {
        string path = directory.Write(relativePath, size);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-2));
        return path;
    }
}
