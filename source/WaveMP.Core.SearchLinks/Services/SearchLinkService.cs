using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.SearchLinks.Services;

internal sealed class SearchLinkService(
    ISearchSubjectRepository subjects,
    ISettingsSnapshot<SearchServiceSettings> settings) : ISearchLinkService
{
    public async Task<SearchLinkSet?> ForTrackAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Compose(await subjects.FindTrackAsync(id, cancellationToken), SearchSubjectKind.Song);
    }

    public async Task<SearchLinkSet?> ForAlbumAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Compose(await subjects.FindAlbumAsync(id, cancellationToken), SearchSubjectKind.Album);
    }

    public async Task<SearchLinkSet?> ForWantedTrackAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Compose(await subjects.FindWantedTrackAsync(id, cancellationToken), SearchSubjectKind.Song);
    }

    private SearchLinkSet? Compose(SearchSubjectRow? subject, SearchSubjectKind kind)
    {
        return subject is null
            ? null
            : SearchLinkComposer.Compose(settings.Current, kind, subject.Artist, subject.Title);
    }
}
