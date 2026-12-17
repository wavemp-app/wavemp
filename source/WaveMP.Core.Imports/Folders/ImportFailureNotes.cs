using System.Globalization;
using System.Text;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// The text file next to a file in <c>_failed</c> that names why it was not imported. It is read by people on the
/// share, not by the clients, so it is written in English and names the stable code of the API as well. Pure.
/// </summary>
public static class ImportFailureNotes
{
    /// <summary>
    /// Extension of the text file, added to the whole name of the file (<c>Song.flac.txt</c>).
    /// </summary>
    public const string Extension = ".txt";

    /// <summary>
    /// The code of the reason as the API names it, e.g. <c>unsupported_format</c>.
    /// </summary>
    public static string CodeOf(ImportErrorCode code)
    {
        string name = code.ToString();
        StringBuilder builder = new(name.Length + 4);
        for (int index = 0; index < name.Length; index++)
        {
            char character = name[index];
            if (char.IsUpper(character) && index > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    /// <summary>
    /// The text of the note.
    /// </summary>
    public static string TextOf(ImportItem item, ImportErrorCode code, DateTimeOffset time)
    {
        StringBuilder builder = new();
        builder.Append("WaveMP did not import this file.\n\n");
        builder.Append("File: ").Append(item.OriginPath ?? item.FileName).Append('\n');
        builder.Append("Reason: ").Append(CodeOf(code)).Append('\n');
        builder.Append(DescriptionOf(code)).Append('\n');
        builder.Append("Time: ")
            .Append(time.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture))
            .Append('\n');
        builder.Append("Import: ").Append(item.Id.ToString("D")).Append('\n');
        builder.Append(
            "\nFix the file and put it into the import folder again, or delete it. This folder is not cleaned up by "
            + "WaveMP.\n");
        return builder.ToString();
    }

    private static string DescriptionOf(ImportErrorCode code)
    {
        return code switch
        {
            ImportErrorCode.UnsupportedFormat =>
                "This is not an audio or video file of the kinds the library uses (see the extensions in the "
                + "settings of the library).",
            ImportErrorCode.Unreadable => "The file is damaged or cannot be read.",
            ImportErrorCode.Protected => "The file is copy-protected (DRM) and cannot be played.",
            ImportErrorCode.AlreadyExists => "A file already exists at its place in the library.",
            ImportErrorCode.TooLarge => "The file is larger than an import takes.",
            ImportErrorCode.Incomplete => "The file did not arrive completely.",
            ImportErrorCode.UploadExpired => "The upload was not finished in time.",
            ImportErrorCode.NoMediaSource => "There is no active media folder to file it into.",
            ImportErrorCode.MediaSourceNotWritable => "The media folder cannot be written.",
            ImportErrorCode.InvalidTarget => "Its path in the library would be too long or invalid.",
            ImportErrorCode.FileMissing => "The file vanished before it was in the library.",
            ImportErrorCode.Duplicate =>
                "The song is already in the library with a file of this kind; the import folder skips duplicates.",
            _ => "Something went wrong; the log of WaveMP has the details.",
        };
    }
}
