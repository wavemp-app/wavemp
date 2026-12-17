using Microsoft.AspNetCore.Mvc;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Audio and video files uploaded whole as multipart/form-data, each in a field <c>files</c>.
/// </summary>
public sealed class UploadImportFilesDto
{
    /// <summary>
    /// The files (100 at most, 1 GiB together); larger files are uploaded in parts.
    /// </summary>
    [FromForm(Name = "files")]
    public IReadOnlyList<IFormFile>? Files { get; init; }
}
