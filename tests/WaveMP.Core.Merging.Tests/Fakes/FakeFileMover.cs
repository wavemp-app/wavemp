using WaveMP.Core.Organizing.Files;

namespace WaveMP.Core.Merging.Tests.Fakes;

/// <summary>
/// Moves files without replacing one, and fails on purpose for a file name of the test.
/// </summary>
internal sealed class FakeFileMover : INoReplaceFileMover
{
    /// <summary>
    /// Moves of a file with this name fail.
    /// </summary>
    public string? FailFor { get; set; }

    public FileMoveResult Move(string sourcePath, string targetPath)
    {
        if (FailFor is not null && Path.GetFileName(sourcePath) == FailFor)
        {
            return new FileMoveResult(FileMoveStatus.Failed, 5);
        }

        if (!File.Exists(sourcePath))
        {
            return FileMoveResult.SourceMissing;
        }

        if (File.Exists(targetPath))
        {
            return FileMoveResult.TargetExists;
        }

        File.Move(sourcePath, targetPath);
        return FileMoveResult.Moved;
    }

    public FileMoveResult Copy(string sourcePath, string targetPath)
    {
        throw new NotSupportedException();
    }
}
