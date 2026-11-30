namespace WaveMP.Core.Images.Encodings;

/// <summary>
/// Writes pictures anew: every picture an admin or the owner of a playlist adds (upload, drop, paste or address) is
/// recognized by its content, decoded and written as a new JPEG picture; metadata such as EXIF and everything else in
/// the file is dropped. Invalid input fails.
/// </summary>
public interface IImageNormalizer
{
    /// <summary>
    /// Decodes a picture of one of the <see cref="AcceptedImages"/> and writes it as a new JPEG picture that fits into
    /// a square of <paramref name="maxSize"/> pixels (never enlarged), optionally cut to the largest square in its
    /// middle.
    /// </summary>
    Task<ImageNormalizeResult> NormalizeAsync(
        ReadOnlyMemory<byte> picture,
        int maxSize,
        bool square = false,
        CancellationToken cancellationToken = default);
}
