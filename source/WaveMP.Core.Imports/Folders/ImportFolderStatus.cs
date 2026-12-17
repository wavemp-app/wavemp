namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// The import folder as the admin sees it.
/// </summary>
/// <param name="Path">Its path in the container.</param>
/// <param name="State">Whether it takes files; checked when asked.</param>
/// <param name="FileEvents">Whether the file system reports changes; otherwise the folder is only polled.</param>
/// <param name="WaitingCount">Files of the folder that wait for the pipeline or are being imported.</param>
/// <param name="FailedCount">Files in <c>_failed</c>.</param>
/// <param name="LastCheckedAt">When the watcher last looked into the folder; <c>null</c> before.</param>
public sealed record ImportFolderStatus(
    string Path,
    ImportFolderState State,
    bool FileEvents,
    int WaitingCount,
    int FailedCount,
    DateTimeOffset? LastCheckedAt);
