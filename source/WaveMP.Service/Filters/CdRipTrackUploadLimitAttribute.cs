using WaveMP.Core.CdRips.Options;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Filters;

/// <summary>
/// Limits the request body of the WAV file of a track of a ripped CD to <see cref="CdRipLimits.MaxTrackBytes"/>;
/// larger bodies are answered with 413 and <c>cdrip.track_too_large</c> (see <see cref="UploadLimitAttribute"/>). The
/// service limits each track to its length in the table of contents.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CdRipTrackUploadLimitAttribute : UploadLimitAttribute
{
    protected override ProblemCodeDto TooLargeCode => ProblemCodeDto.CdRipTrackTooLarge;

    protected override long MaxUploadBytes(IServiceProvider services)
    {
        return CdRipLimits.MaxTrackBytes;
    }
}
