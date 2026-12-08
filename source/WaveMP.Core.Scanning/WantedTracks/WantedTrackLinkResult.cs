namespace WaveMP.Core.Scanning.WantedTracks;

/// <summary>
/// What <see cref="WantedTrackLinker.LinkAsync"/> did.
/// </summary>
/// <param name="Attached">Wanted songs whose entries a song of the library took over.</param>
/// <param name="PossibleMatches">New possible matches for the admin.</param>
/// <param name="Removed">Wanted songs removed because no playlist wants them any more.</param>
public sealed record WantedTrackLinkResult(int Attached, int PossibleMatches, int Removed)
{
    public static WantedTrackLinkResult None { get; } = new(0, 0, 0);
}
