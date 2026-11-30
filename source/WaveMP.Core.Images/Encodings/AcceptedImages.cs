using WaveMP.Core.Library.Covers;

namespace WaveMP.Core.Images.Encodings;

/// <summary>
/// The formats of pictures an admin or the owner of a playlist may add, recognized by their content, never by a file
/// extension or a content type a client or a web server names.
/// </summary>
public static class AcceptedImages
{
    public static IReadOnlyList<string> ContentTypes { get; } =
        [ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP];

    /// <summary>
    /// The accepted format of a picture by its first bytes, or <c>null</c>.
    /// </summary>
    public static string? Detect(ReadOnlySpan<byte> picture)
    {
        return ImageFormats.Detect(picture) is { } contentType && ContentTypes.Contains(contentType)
            ? contentType
            : null;
    }
}
