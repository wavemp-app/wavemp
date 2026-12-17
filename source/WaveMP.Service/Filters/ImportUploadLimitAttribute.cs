using WaveMP.Core.Imports.Options;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Filters;

/// <summary>
/// Limits the request body of an upload of whole files as multipart form to
/// <see cref="ImportLimits.MaxMultipartBytes"/> plus the room of the multipart framing; larger bodies are answered
/// with 413 and <c>import.too_large</c> (see <see cref="UploadLimitAttribute"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ImportUploadLimitAttribute : UploadLimitAttribute
{
    protected override ProblemCodeDto TooLargeCode => ProblemCodeDto.ImportTooLarge;

    protected override long MaxUploadBytes(IServiceProvider services)
    {
        return ImportLimits.MaxMultipartBytes;
    }
}
