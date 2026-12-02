using WaveMP.Core.OnlineMetadata.Clients;

namespace WaveMP.Core.ArtistPictures.Lookups;

/// <summary>
/// How an answer of an online service becomes the outcome of a step of the online lookup.
/// </summary>
internal static class ArtistLookupStatuses
{
    /// <summary>
    /// The outcome of a request for information (search, artist, item, file list): switched off, limited, or a
    /// service that cannot be used.
    /// </summary>
    public static ArtistLookupStatus Of(OnlineStatus status)
    {
        return status switch
        {
            OnlineStatus.Disabled => ArtistLookupStatus.Disabled,
            OnlineStatus.RateLimited => ArtistLookupStatus.RateLimited,
            _ => ArtistLookupStatus.Unavailable,
        };
    }

    /// <summary>
    /// The outcome of the download of a picture: like <see cref="Of"/>, but a picture the service does not have (404)
    /// is <see cref="ArtistLookupStatus.NoPicture"/>.
    /// </summary>
    public static ArtistLookupStatus OfPicture(OnlineStatus status)
    {
        return status == OnlineStatus.NotFound ? ArtistLookupStatus.NoPicture : Of(status);
    }
}
