namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// A file in the import folder as the watcher saw it.
/// </summary>
/// <param name="RelativePath">Its place in the import folder, separated by <c>/</c>.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="LastWriteTimeUtc">Its last change.</param>
public sealed record ImportFolderFile(string RelativePath, long Size, DateTime LastWriteTimeUtc);
