using WaveMP.Core.OnlineMetadata.Pictures;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class PictureSearchMappingExtensions
{
    public static PictureCandidatesDto ToDto(this PictureSearchResult result)
    {
        return new PictureCandidatesDto
        {
            Candidates = [.. result.Candidates.Select(candidate => new PictureCandidateDto
            {
                ReleaseId = candidate.ReleaseId,
                Album = candidate.Album,
                Artist = candidate.Artist,
                Date = candidate.Date,
                Country = candidate.Country,
                Format = candidate.Format,
                Agreement = candidate.Agreement,
            })],
        };
    }
}
