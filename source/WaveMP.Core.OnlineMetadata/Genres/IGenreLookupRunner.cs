namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// One run of the lookup of missing genres (job <c>genre-lookup</c>).
/// </summary>
public interface IGenreLookupRunner
{
    Task<GenreLookupJobResult> RunAsync(CancellationToken cancellationToken = default);
}
