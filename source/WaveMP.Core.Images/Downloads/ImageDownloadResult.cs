namespace WaveMP.Core.Images.Downloads;

/// <summary>
/// A picture loaded from an address, or that it could not be loaded. The reason is never part of the result: it is
/// logged only, so the loading cannot be used to explore the network.
/// </summary>
/// <param name="Content">The picture as loaded, <c>null</c> if it could not be loaded.</param>
/// <param name="ContentType">Its format, recognized by its content.</param>
public sealed record ImageDownloadResult(byte[]? Content, string? ContentType)
{
    public static ImageDownloadResult Failed { get; } = new(null, null);

    public bool Succeeded => Content is not null;
}
