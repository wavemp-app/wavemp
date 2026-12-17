namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// The state of the import folder after the last look of the watcher.
/// </summary>
/// <param name="State">Whether it takes files.</param>
/// <param name="FileEvents">Whether the file system reports changes; otherwise the folder is only polled.</param>
/// <param name="LastCheckedAt">When the watcher last looked into the folder; <c>null</c> before.</param>
public sealed record ImportFolderWatch(ImportFolderState State, bool FileEvents, DateTimeOffset? LastCheckedAt);
