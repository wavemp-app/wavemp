using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A kind of file without a link to the library that the clean-up offers.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryCleanupCategoryDto>))]
public enum LibraryCleanupCategoryDto
{
    /// <summary>
    /// Picture files of the media folders that are the picture of no album, song or artist (e.g. a
    /// <c>folder.jpg</c> of earlier versions). They go into the trash.
    /// </summary>
    UnusedPictures,

    /// <summary>
    /// Lyrics files (<c>.lrc</c>) of the media folders without a song of the same name. They go into the trash.
    /// </summary>
    UnusedLyrics,

    /// <summary>
    /// The copies of replaced pictures in the data folder, also copies without an entry. They are deleted, and with
    /// them their entries in the lists of replaced pictures.
    /// </summary>
    ReplacedPictureCopies,

    /// <summary>
    /// The copies of replaced lyrics in the data folder, also copies without an entry. They are deleted, and with them
    /// their entries in the lists of replaced lyrics.
    /// </summary>
    ReplacedLyricsCopies,

    /// <summary>
    /// Covers of the online search in the data folder whose album or song is gone. They are deleted.
    /// </summary>
    OnlineCoversWithoutOwner,

    /// <summary>
    /// Folders of the media folders without any file in them or in their subfolders. They are removed.
    /// </summary>
    EmptyFolders,

    /// <summary>
    /// Unfinished files of WaveMP older than an hour that an interrupted operation left behind: hidden files
    /// <c>.wavemp-…</c> in the media folders (they go into the trash) and unfinished pictures in the data folder (they
    /// are deleted).
    /// </summary>
    Leftovers,

    /// <summary>
    /// The files of the cache (scaled covers, transcoded media, answers of online lookups). The cache is cleared.
    /// </summary>
    Cache,

    /// <summary>
    /// Files of the media folders that the library does not use by their extension, e.g. a PDF booklet. Never
    /// selected by default. They go into the trash.
    /// </summary>
    UnknownFiles,
}
