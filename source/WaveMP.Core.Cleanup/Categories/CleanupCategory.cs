namespace WaveMP.Core.Cleanup.Categories;

/// <summary>
/// A kind of file without a link to the library that the clean-up offers, in the order the clean-up lists them.
/// </summary>
public enum CleanupCategory
{
    /// <summary>
    /// Picture files of the media folders that are the picture of no album, song or artist, e.g. a <c>folder.jpg</c>
    /// of earlier versions or a second cover next to <c>cover.jpg</c>. They go into the trash.
    /// </summary>
    UnusedPictures,

    /// <summary>
    /// Lyrics files (<c>.lrc</c>) of the media folders without a song of the same name. They go into the trash.
    /// </summary>
    UnusedLyrics,

    /// <summary>
    /// The copies of replaced pictures in the data folder (<c>library-images/replaced</c>), also copies without an
    /// entry. They are deleted, and with them their entries in the list of replaced pictures.
    /// </summary>
    ReplacedPictureCopies,

    /// <summary>
    /// The copies of replaced lyrics in the data folder (<c>lyrics/replaced</c>), also copies without an entry. They
    /// are deleted, and with them their entries in the list of replaced lyrics.
    /// </summary>
    ReplacedLyricsCopies,

    /// <summary>
    /// Covers of the online search in the data folder (<c>online-covers</c>) whose album or song is gone. They are
    /// deleted.
    /// </summary>
    OnlineCoversWithoutOwner,

    /// <summary>
    /// Folders of the media folders without any file in them or in their subfolders. They are removed.
    /// </summary>
    EmptyFolders,

    /// <summary>
    /// Unfinished files of WaveMP that an interrupted operation left behind and that are older than an hour: hidden
    /// files <c>.wavemp-…</c> in the media folders (they go into the trash) and unfinished pictures in the data folder
    /// (they are deleted).
    /// </summary>
    Leftovers,

    /// <summary>
    /// The files of the cache (scaled covers, transcoded media, answers of online lookups). The cache is cleared; it
    /// fills again when the files are needed.
    /// </summary>
    Cache,

    /// <summary>
    /// Files of the media folders that the library does not use, by their extension, e.g. a PDF booklet or a text
    /// file. Never selected by default. They go into the trash.
    /// </summary>
    UnknownFiles,
}
