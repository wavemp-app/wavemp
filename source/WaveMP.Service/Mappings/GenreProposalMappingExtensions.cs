using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class GenreProposalMappingExtensions
{
    public static GenreProposalDto ToDto(this GenreProposalRow row)
    {
        return new GenreProposalDto
        {
            Genre = row.Genre,
            Source = row.Source.ToDto(),
            Identification = row.Identification?.ToDto(),
            LookedUpAt = row.LookedUpAt,
        };
    }

    public static GenreProposalSourceDto ToDto(this GenreProposalSource source)
    {
        return source switch
        {
            GenreProposalSource.MusicBrainzRecording => GenreProposalSourceDto.MusicBrainzRecording,
            GenreProposalSource.MusicBrainzReleaseGroup => GenreProposalSourceDto.MusicBrainzReleaseGroup,
            GenreProposalSource.MusicBrainzArtist => GenreProposalSourceDto.MusicBrainzArtist,
            GenreProposalSource.LastFmTrack => GenreProposalSourceDto.LastFmTrack,
            GenreProposalSource.LastFmArtist => GenreProposalSourceDto.LastFmArtist,
            GenreProposalSource.Discogs => GenreProposalSourceDto.Discogs,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown source."),
        };
    }

    public static GenreLookupIdentificationDto ToDto(this GenreLookupIdentification identification)
    {
        return identification switch
        {
            GenreLookupIdentification.MusicBrainzId => GenreLookupIdentificationDto.MusicBrainzId,
            GenreLookupIdentification.Search => GenreLookupIdentificationDto.Search,
            GenreLookupIdentification.Fingerprint => GenreLookupIdentificationDto.Fingerprint,
            _ => throw new ArgumentOutOfRangeException(nameof(identification), identification, "Unknown way."),
        };
    }

    public static GenreProposalApplicationDto ToDto(
        this GenreProposalApplyResult result,
        IReadOnlyList<TrackReviewDto> reviews)
    {
        return new GenreProposalApplicationDto
        {
            AppliedCount = result.AppliedCount,
            SkippedCount = result.SkippedCount,
            Tracks =
            [
                .. result.Items.Select(item => new GenreProposalApplicationTrackDto
                {
                    TrackId = item.TrackId,
                    Outcome = item.Outcome.ToDto(),
                    Genre = item.Genre,
                }),
            ],
            Reviews = reviews,
        };
    }

    public static GenreProposalApplyOutcomeDto ToDto(this GenreProposalApplyOutcome outcome)
    {
        return outcome switch
        {
            GenreProposalApplyOutcome.Applied => GenreProposalApplyOutcomeDto.Applied,
            GenreProposalApplyOutcome.NoProposal => GenreProposalApplyOutcomeDto.NoProposal,
            GenreProposalApplyOutcome.NoAudio => GenreProposalApplyOutcomeDto.NoAudio,
            GenreProposalApplyOutcome.NotWritable => GenreProposalApplyOutcomeDto.NotWritable,
            GenreProposalApplyOutcome.NotFound => GenreProposalApplyOutcomeDto.NotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown outcome."),
        };
    }
}
