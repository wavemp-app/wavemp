using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Options;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Filters;

/// <summary>
/// Limits the JSON body of a change of several tracks, which may carry a cover as base64: room for the largest cover
/// (<see cref="LibraryImageOptions.MaxUploadBytes"/>) in base64 plus the rest of the request. Larger bodies are
/// answered with 413 and <c>cover.too_large</c> (see <see cref="UploadLimitAttribute"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TrackMetadataBatchLimitAttribute : UploadLimitAttribute
{
    protected override ProblemCodeDto TooLargeCode => ProblemCodeDto.CoverTooLarge;

    protected override long MaxUploadBytes(IServiceProvider services)
    {
        long maxBytes = services.GetRequiredService<IOptions<LibraryImageOptions>>().Value.MaxUploadBytes;
        return Base64Length(maxBytes);
    }

    /// <summary>
    /// The length of the base64 text of so many bytes.
    /// </summary>
    internal static long Base64Length(long bytes)
    {
        return (bytes + 2) / 3 * 4;
    }
}
