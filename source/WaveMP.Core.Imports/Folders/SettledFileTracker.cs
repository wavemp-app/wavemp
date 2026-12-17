namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// Decides when a file of the import folder is complete: its size and time of change stayed the same for the settle
/// time. A file is handed out once; it is handed out again only after it changed (e.g. it was copied anew) or after it
/// vanished and came back. Not thread-safe; the watcher uses it from its loop only.
/// </summary>
internal sealed class SettledFileTracker(TimeSpan settleTime)
{
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>
    /// Notes the files of a look into the folder and returns those that are complete now and were not handed out yet.
    /// Files that are gone are forgotten.
    /// </summary>
    public IReadOnlyList<ImportFolderFile> Observe(IReadOnlyCollection<ImportFolderFile> files, DateTimeOffset now)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<ImportFolderFile> settled = [];
        foreach (ImportFolderFile file in files)
        {
            seen.Add(file.RelativePath);
            if (!_entries.TryGetValue(file.RelativePath, out Entry? entry)
                || entry.Size != file.Size
                || entry.LastWriteTimeUtc != file.LastWriteTimeUtc)
            {
                // New or changed since the last look: it has to stay like this for the settle time.
                _entries[file.RelativePath] = new Entry(file.Size, file.LastWriteTimeUtc, now);
                continue;
            }

            if (!entry.HandedOut && now - entry.Since >= settleTime)
            {
                entry.HandedOut = true;
                settled.Add(file);
            }
        }

        foreach (string gone in _entries.Keys.Where(path => !seen.Contains(path)).ToList())
        {
            _entries.Remove(gone);
        }

        return settled;
    }

    /// <summary>
    /// When the next file that waits will have settled; <c>null</c> if none waits.
    /// </summary>
    public DateTimeOffset? NextDue()
    {
        DateTimeOffset? next = null;
        foreach (Entry entry in _entries.Values)
        {
            if (!entry.HandedOut && (next is null || entry.Since + settleTime < next))
            {
                next = entry.Since + settleTime;
            }
        }

        return next;
    }

    /// <summary>
    /// Hands a file out again at the next look, e.g. because it could not be taken.
    /// </summary>
    public void Retry(string relativePath)
    {
        if (_entries.TryGetValue(relativePath, out Entry? entry))
        {
            entry.HandedOut = false;
        }
    }

    /// <summary>
    /// Forgets all files, e.g. while the import folder is off.
    /// </summary>
    public void Clear()
    {
        _entries.Clear();
    }

    private sealed class Entry(long size, DateTime lastWriteTimeUtc, DateTimeOffset since)
    {
        public long Size { get; } = size;

        public DateTime LastWriteTimeUtc { get; } = lastWriteTimeUtc;

        /// <summary>
        /// Since when the file has this size and time of change.
        /// </summary>
        public DateTimeOffset Since { get; } = since;

        public bool HandedOut { get; set; }
    }
}
