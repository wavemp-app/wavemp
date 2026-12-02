using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Primitives;
using WaveMP.Core.Streaming.Decisions;
using WaveMP.Core.Streaming.Signatures;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;

namespace WaveMP.Service.Signatures;

/// <summary>
/// Builds the signed media URLs of the API for the user and session of a request: the audio stream, the video stream,
/// the HLS master playlist and, for casting devices, the cover. An HLS playlist appends the same signed query to each
/// of its URIs, because the signature covers the kind of media and the track, not the path.
/// </summary>
public sealed class MediaUrlFactory(IMediaUrlIssuer issuer, LinkGenerator links)
{
    /// <summary>
    /// Route name (operation id) of the audio stream of a track.
    /// </summary>
    public const string StreamTrackRoute = "StreamTrack";

    /// <summary>
    /// Route name (operation id) of the video stream of a track.
    /// </summary>
    public const string StreamTrackVideoRoute = "StreamTrackVideo";

    /// <summary>
    /// Route name (operation id) of the remuxed video of a track.
    /// </summary>
    public const string StreamTrackVideoRemuxRoute = "StreamTrackVideoRemux";

    /// <summary>
    /// Query parameter of the remuxed video that selects what happens with its sound.
    /// </summary>
    public const string RemuxAudioParameter = "audio";

    /// <summary>
    /// Route name (operation id) of the HLS master playlist of a track.
    /// </summary>
    public const string HlsMasterPlaylistRoute = "GetTrackHlsMasterPlaylist";

    /// <summary>
    /// Route name (operation id) of the cover of a track.
    /// </summary>
    public const string TrackCoverRoute = "GetTrackCover";

    /// <summary>
    /// Route name (operation id) of the preview of a picture the online lookup of artist pictures found.
    /// </summary>
    public const string ArtistPictureCandidatePreviewRoute = "GetArtistPictureCandidatePreview";

    /// <summary>
    /// Name of the route value with the id of the candidate of the online lookup of artist pictures.
    /// </summary>
    public const string CandidateIdRouteValue = "candidateId";

    /// <summary>
    /// Query parameter of the master playlist that selects the media.
    /// </summary>
    public const string HlsMediaParameter = "media";

    /// <summary>
    /// Query parameter of the cover that selects its size.
    /// </summary>
    public const string CoverSizeParameter = "size";

    /// <summary>
    /// Size of the cover for casting devices: a large one, for TV screens.
    /// </summary>
    public const int CastCoverSize = 1000;

    /// <summary>
    /// The signed URL of the audio stream of a track, valid for the configured lifetime of the target plus the duration
    /// of the track.
    /// </summary>
    public MediaUrl CreateAudioStreamUrl(
        HttpContext context,
        Guid trackId,
        TimeSpan? duration,
        MediaUrlTarget target = MediaUrlTarget.Local)
    {
        return Create(context, MediaResource.TrackAudio, StreamTrackRoute, trackId, duration, target: target);
    }

    /// <summary>
    /// The signed URL of the video stream of a track.
    /// </summary>
    public MediaUrl CreateVideoStreamUrl(
        HttpContext context,
        Guid trackId,
        TimeSpan? duration,
        MediaUrlTarget target = MediaUrlTarget.Local)
    {
        return Create(context, MediaResource.TrackVideo, StreamTrackVideoRoute, trackId, duration, target: target);
    }

    /// <summary>
    /// The signed URL of the remuxed video of a track; it shares the kind of media of the video stream.
    /// </summary>
    public MediaUrl CreateVideoRemuxUrl(
        HttpContext context,
        Guid trackId,
        RemuxAudioDto audio,
        TimeSpan? duration,
        MediaUrlTarget target = MediaUrlTarget.Local)
    {
        return Create(
            context,
            MediaResource.TrackVideo,
            StreamTrackVideoRemuxRoute,
            trackId,
            duration,
            QueryString.Create(RemuxAudioParameter, audio.ToString()),
            target);
    }

    /// <summary>
    /// The signed URL of the HLS master playlist of a track for the media (the name of <see cref="HlsMediaDto"/>).
    /// </summary>
    public MediaUrl CreateHlsMasterUrl(
        HttpContext context,
        Guid trackId,
        HlsMediaDto media,
        TimeSpan? duration,
        MediaUrlTarget target = MediaUrlTarget.Local)
    {
        return Create(
            context,
            MediaResource.TrackHls,
            HlsMasterPlaylistRoute,
            trackId,
            duration,
            QueryString.Create(HlsMediaParameter, media.ToString()),
            target);
    }

    /// <summary>
    /// The signed URL of the sound of a track as decided: the file for direct play, the HLS master playlist of the
    /// sound for transcoding (of the video with <see cref="HlsMediaDto.VideoSound"/>); <c>null</c> if the track has to
    /// be transcoded and transcoding is unavailable or the duration of the track is unknown.
    /// </summary>
    public MediaUrl? CreatePlaybackUrl(
        HttpContext context,
        Guid trackId,
        PlaybackMethod method,
        TimeSpan? duration,
        bool transcodingAvailable,
        MediaUrlTarget target = MediaUrlTarget.Local,
        HlsMediaDto media = HlsMediaDto.Audio)
    {
        if (method == PlaybackMethod.DirectPlay)
        {
            return CreateAudioStreamUrl(context, trackId, duration, target);
        }

        return transcodingAvailable && duration > TimeSpan.Zero
            ? CreateHlsMasterUrl(context, trackId, media, duration, target)
            : null;
    }

    /// <summary>
    /// The signed URL of the cover of a track in the size for casting devices, valid as long as a stream URL of the
    /// same target and duration.
    /// </summary>
    public MediaUrl CreateCoverUrl(
        HttpContext context,
        Guid trackId,
        TimeSpan? duration,
        MediaUrlTarget target = MediaUrlTarget.Cast)
    {
        return Create(
            context,
            MediaResource.TrackCover,
            TrackCoverRoute,
            trackId,
            duration,
            QueryString.Create(CoverSizeParameter, CastCoverSize.ToString(CultureInfo.InvariantCulture)),
            target);
    }

    /// <summary>
    /// The signed URL of the preview of a candidate of the online lookup of artist pictures, in the largest preview
    /// size, valid for the short lifetime of previews. The signature covers the candidate (its id of 32 hexadecimal
    /// digits is a GUID); <c>null</c> for an id of another form.
    /// </summary>
    public MediaUrl? CreateArtistPictureCandidatePreviewUrl(HttpContext context, Guid artistId, string candidateId)
    {
        if (!Guid.TryParseExact(candidateId, "N", out Guid candidate))
        {
            return null;
        }

        ClaimsPrincipal user = context.User;
        SignedMediaUrl signed = issuer.Issue(
            MediaResource.ArtistPictureCandidate,
            candidate,
            user.GetUserId(),
            user.GetSessionId(),
            target: MediaUrlTarget.Preview);
        string path = links.GetPathByName(
                context,
                ArtistPictureCandidatePreviewRoute,
                new RouteValueDictionary { ["id"] = artistId, [CandidateIdRouteValue] = candidateId })
            ?? throw new InvalidOperationException($"The route '{ArtistPictureCandidatePreviewRoute}' does not exist.");
        return new MediaUrl(path + ToQuery(signed), signed.Claims.ExpiresAt);
    }

    /// <summary>
    /// The signed query for the URIs inside an HLS playlist: the one of the request if it came with a signed URL, so
    /// all URIs of a playback share one signature, otherwise (a request with the session token) a new one.
    /// </summary>
    public QueryString SignedQueryFor(HttpContext context, MediaResource resource, Guid trackId, TimeSpan? duration)
    {
        IQueryCollection query = context.Request.Query;
        string[] names =
        [
            MediaSignatureDefaults.UserIdParameter,
            MediaSignatureDefaults.SessionIdParameter,
            MediaSignatureDefaults.ExpiresParameter,
            MediaSignatureDefaults.SignatureParameter,
        ];
        if (context.User.Identity?.AuthenticationType == MediaSignatureDefaults.AuthenticationScheme
            && names.All(name => query.TryGetValue(name, out StringValues values) && values.Count == 1))
        {
            return QueryString.Create(names.Select(name => new KeyValuePair<string, string?>(name, query[name])));
        }

        ClaimsPrincipal user = context.User;
        return ToQuery(issuer.Issue(resource, trackId, user.GetUserId(), user.GetSessionId(), duration));
    }

    /// <summary>
    /// The signed URL of the endpoint <paramref name="routeName"/> (with the route value <c>id</c>) for one kind of
    /// media of a track and a target. The path includes the path base of the request.
    /// </summary>
    public MediaUrl Create(
        HttpContext context,
        MediaResource resource,
        string routeName,
        Guid trackId,
        TimeSpan? duration,
        QueryString query = default,
        MediaUrlTarget target = MediaUrlTarget.Local)
    {
        ClaimsPrincipal user = context.User;
        SignedMediaUrl signed = issuer.Issue(
            resource,
            trackId,
            user.GetUserId(),
            user.GetSessionId(),
            duration,
            target);
        string path = links.GetPathByName(context, routeName, new { id = trackId })
            ?? throw new InvalidOperationException($"The route '{routeName}' does not exist.");
        return new MediaUrl(path + query.Add(ToQuery(signed)), signed.Claims.ExpiresAt);
    }

    /// <summary>
    /// The query of a signed media URL, starting with <c>?</c>.
    /// </summary>
    public static QueryString ToQuery(SignedMediaUrl signed)
    {
        MediaUrlClaims claims = signed.Claims;
        return QueryString.Create(new KeyValuePair<string, string?>[]
        {
            new(
                MediaSignatureDefaults.UserIdParameter,
                claims.UserId.ToString("D", CultureInfo.InvariantCulture)),
            new(
                MediaSignatureDefaults.SessionIdParameter,
                claims.SessionId.ToString("D", CultureInfo.InvariantCulture)),
            new(
                MediaSignatureDefaults.ExpiresParameter,
                claims.ExpiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            new(MediaSignatureDefaults.SignatureParameter, signed.Signature),
        });
    }
}
