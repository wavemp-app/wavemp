using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Tests.Fakes;

/// <summary>
/// The replaced pictures in memory, as the repository keeps them.
/// </summary>
internal sealed class FakeReplacedPictureRepository : IReplacedPictureRepository
{
    public List<ReplacedPicture> Pictures { get; } = [];

    public Task AddAsync(IReadOnlyList<ReplacedPicture> pictures, CancellationToken cancellationToken = default)
    {
        Pictures.AddRange(pictures);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReplacedPicture>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ReplacedPicture>>([.. Pictures
            .Where(picture => picture.SourceId == sourceId && picture.DirectoryPath == directoryPath)
            .OrderByDescending(picture => picture.ReplacedAt)
            .ThenByDescending(picture => picture.Id)]);
    }

    public Task<ReplacedPicture?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Pictures.FirstOrDefault(picture => picture.Id == id));
    }
}
