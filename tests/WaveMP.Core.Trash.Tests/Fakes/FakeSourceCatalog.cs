using WaveMP.Core.Metadata.Sources;

namespace WaveMP.Core.Trash.Tests.Fakes;

/// <summary>
/// The media sources of a test.
/// </summary>
internal sealed class FakeSourceCatalog : IMediaSourceCatalog
{
    public event EventHandler? Changed;

    public List<MediaSourceInfo> List { get; } = [];

    public IReadOnlyList<MediaSourceInfo> Sources => List;

    public MediaSourceInfo Add(string rootPath, string name = "Music")
    {
        MediaSourceInfo source = new(Guid.NewGuid(), name, rootPath, IsActive: true, FollowsMediaPath: false);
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
