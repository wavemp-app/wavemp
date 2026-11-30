namespace WaveMP.Core.Images.Downloads;

/// <summary>
/// Loads a picture once from an address an admin or the owner of a playlist entered, so it can be stored locally
/// (never linked). Only <c>http</c> and <c>https</c>; addresses in the local network are allowed. The limits of
/// <see cref="Options.ImageDownloadOptions"/> apply (time, size, redirects), and only responses that are real
/// pictures count: a JPEG, PNG or WebP picture by its content that can be decoded. No cookies and no credentials are
/// sent.
/// </summary>
public interface IImageDownloader
{
    Task<ImageDownloadResult> DownloadAsync(string address, CancellationToken cancellationToken = default);
}
