using System.Text;
using WaveMP.Core.Imports.Options;

namespace WaveMP.Core.Imports.Files;

/// <summary>
/// Cleans the names of imported files as clients send them: only the last part of a path, without control characters
/// and white space at the ends, in Unicode normal form C, at most <see cref="ImportLimits.MaxFileNameLength"/>
/// characters with the extension kept. The name is only shown and gives the extension and the fallback base name; the
/// place in the library comes from the layout template. Pure.
/// </summary>
public static class ImportFileNames
{
    /// <summary>
    /// The cleaned name, or <c>null</c> if nothing usable is left (empty, <c>.</c> or <c>..</c>).
    /// </summary>
    public static string? Clean(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string name = fileName;
        int separator = name.LastIndexOfAny(['/', '\\']);
        if (separator >= 0)
        {
            name = name[(separator + 1)..];
        }

        StringBuilder builder = new(name.Length);
        foreach (char character in name)
        {
            if (!char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        name = builder.ToString().Trim();
        if (!name.IsNormalized(NormalizationForm.FormC))
        {
            name = name.Normalize(NormalizationForm.FormC);
        }

        if (name.Length == 0 || name is "." or "..")
        {
            return null;
        }

        return name.Length <= ImportLimits.MaxFileNameLength ? name : Shorten(name);
    }

    /// <summary>
    /// Cuts the base name so the name with its extension fits, without splitting a surrogate pair.
    /// </summary>
    private static string Shorten(string name)
    {
        int dot = name.LastIndexOf('.');
        string extension = dot > 0 && name.Length - dot <= 16 ? name[dot..] : string.Empty;
        int length = ImportLimits.MaxFileNameLength - extension.Length;
        if (char.IsHighSurrogate(name[length - 1]))
        {
            length--;
        }

        return name[..length].TrimEnd() + extension;
    }
}
