using WaveMP.Core.Library.Covers;

namespace WaveMP.Core.Images.Covers;

/// <summary>
/// The extensions of pictures written next to the media files.
/// </summary>
public static class LibraryImageExtensions
{
    /// <summary>
    /// The extension of a picture of the type that the library reads (one of the image extensions of the settings);
    /// <c>null</c> if the library would not read it.
    /// </summary>
    public static string? Of(string? contentType, IReadOnlyList<string> imageExtensions)
    {
        string[] candidates = contentType switch
        {
            ImageFormats.Jpeg => ["jpg", "jpeg"],
            ImageFormats.Png => ["png"],
            ImageFormats.WebP => ["webp"],
            ImageFormats.Gif => ["gif"],
            ImageFormats.Bmp => ["bmp"],
            _ => [],
        };
        return candidates.FirstOrDefault(candidate =>
            imageExtensions.Contains(candidate, StringComparer.OrdinalIgnoreCase));
    }
}
