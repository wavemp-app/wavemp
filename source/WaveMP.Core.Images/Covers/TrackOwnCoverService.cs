using WaveMP.Core.Library.Covers;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Images.Covers;

internal sealed class TrackOwnCoverService(
    ICoverService covers,
    ICoverSourceReader reader,
    ILibraryCoverService library) : ITrackOwnCoverService
{
    public async Task<TrackCoverState?> GetStateAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        CoverCandidates shown = await covers.GetTrackCandidatesAsync(trackId, cancellationToken);
        if (!shown.OwnerExists)
        {
            return null;
        }

        CoverCandidates own = await covers.GetTrackOwnCandidatesAsync(trackId, cancellationToken);
        return StateOf(shown.Ordered, own.Ordered);
    }

    public async Task<LibraryCoverSaveResult> KeepEmbeddedAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        CoverCandidates own = await covers.GetTrackOwnCandidatesAsync(trackId, cancellationToken);
        if (!own.OwnerExists)
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NotFound);
        }

        if (own.Ordered is not [{ Source: CoverSource.Embedded } embedded, ..])
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NoEmbeddedCover);
        }

        CoverImage? image = await reader.OpenAsync(embedded, cancellationToken);
        if (image is null)
        {
            return LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.Unreadable);
        }

        byte[] picture;
        await using (image.Content)
        {
            using MemoryStream copy = new();
            await image.Content.CopyToAsync(copy, cancellationToken);
            picture = copy.ToArray();
        }

        return await library.UploadAsync(LibraryCoverOwner.Track(trackId), picture, null, cancellationToken);
    }

    /// <summary>
    /// The cover of a song from the covers it shows (<see cref="CoverResolver.OrderForTrack"/>) and its own covers
    /// (<see cref="CoverResolver.OrderOwn"/>).
    /// </summary>
    internal static TrackCoverState StateOf(
        IReadOnlyList<CoverCandidateRow> shown,
        IReadOnlyList<CoverCandidateRow> own)
    {
        bool albumHasPicture = shown.Count > 0 && CoverResolver.IsAlbumCover(shown[0]);
        TrackOwnCoverKind ownKind = own.Count == 0
            ? TrackOwnCoverKind.None
            : own[0].Source switch
            {
                CoverSource.Online => TrackOwnCoverKind.DataFolder,
                CoverSource.Embedded => TrackOwnCoverKind.Embedded,
                _ => TrackOwnCoverKind.File,
            };
        TrackShownCover shownCover = albumHasPicture
            ? TrackShownCover.Album
            : ownKind == TrackOwnCoverKind.None ? TrackShownCover.None : TrackShownCover.Own;
        return new TrackCoverState(shownCover, ownKind, albumHasPicture);
    }
}
