using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Caching.Images;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Library.Covers;

namespace WaveMP.Core.Images.Encodings;

internal sealed class ImageNormalizer(
    ICoverImageEncoder encoder,
    IOptions<LibraryImageOptions> options,
    ILogger<ImageNormalizer> logger) : IImageNormalizer
{
    public async Task<ImageNormalizeResult> NormalizeAsync(
        ReadOnlyMemory<byte> picture,
        int maxSize,
        bool square = false,
        CancellationToken cancellationToken = default)
    {
        string? contentType = ImageFormats.Detect(picture.Span);
        if (contentType is null || !AcceptedImages.ContentTypes.Contains(contentType))
        {
            return new ImageNormalizeResult(ImageNormalizeStatus.UnsupportedFormat);
        }

        string folder = options.Value.TemporaryPath;
        string output = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            Directory.CreateDirectory(folder);
            using MemoryStream source = new(picture.ToArray(), writable: false);
            CoverEncodeStatus status = await encoder.EncodeAsync(
                source,
                contentType,
                [new CoverEncodeTarget(maxSize, output, Square: square, Format: CoverEncodeFormat.Jpeg)],
                cancellationToken);
            return status switch
            {
                CoverEncodeStatus.Encoded => new ImageNormalizeResult(
                    ImageNormalizeStatus.Normalized,
                    await File.ReadAllBytesAsync(output, cancellationToken)),
                CoverEncodeStatus.Unavailable => new ImageNormalizeResult(ImageNormalizeStatus.Unavailable),
                _ => new ImageNormalizeResult(ImageNormalizeStatus.Unreadable),
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "A picture cannot be converted in the folder {Folder}", folder);
            return new ImageNormalizeResult(ImageNormalizeStatus.Unavailable);
        }
        finally
        {
            TryDelete(output);
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(exception, "The converted picture {Path} cannot be removed", path);
        }
    }
}
