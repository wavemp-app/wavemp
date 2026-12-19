using WaveMP.Core.Metadata.Sources;

namespace WaveMP.Core.Merging.Tests.Fakes;

/// <summary>
/// The media sources of a test.
/// </summary>
internal sealed class FakeSourceCatalog : IMediaSourceCatalog
{
    public event EventHandler? Changed;

    public List<MediaSourceInfo> List { get; } = [];

    public IReadOnlyList<MediaSourceInfo> Sources => List;

    public MediaSourceInfo Add(Guid id, string rootPath)
    {
        MediaSourceInfo source = new(id, "Music", rootPath, IsActive: true, FollowsMediaPath: false);
        List.Add(source);
        return source;
    }

    public MediaSourceInfo? Find(Guid id)
    {
        return List.FirstOrDefault(source => source.Id == id);
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }
}
