namespace WaveMP.Service.Dtos;

/// <summary>
/// The imports of the files of one upload as multipart form, in the order of the files.
/// </summary>
public sealed class ImportBatchDto
{
    public required IReadOnlyList<ImportDto> Items { get; init; }
}
