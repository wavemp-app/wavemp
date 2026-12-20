using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ArtistPictures.Pictures;
using WaveMP.Core.ArtistPictures.Stores;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Caching.Images;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ArtistPictures.Lookups;

internal sealed class ArtistPictureLookupService(
    IArtistPictureRepository pictures,
    IArtistPictureStore store,
    IArtistPictureFolders folders,
    ArtistLookupCache cache,
    IMusicBrainzArtistClient musicBrainz,
    IWikidataClient wikidata,
    IWikimediaCommonsClient commons,
    IFanartTvClient fanartTv,
    ICoverImageEncoder encoder,
    IArtistAliasLookupService aliasLookup,
    IServiceKeyProvider keys,
    ISettingsSnapshot<ArtistPictureSettings> settings,
    ISettingsSnapshot<OnlineMetadataSettings> onlineSettings,
    TimeProvider timeProvider,
    ILogger<ArtistPictureLookupService> logger) : IArtistPictureLookupService
{
    private readonly MusicBrainzArtistDetailsLoader _details = new(cache, musicBrainz, onlineSettings);

    /// <summary>
    /// The sizes of the previews; a request is rounded up to the next one.
    /// </summary>
    internal static readonly int[] PreviewSizes = [300, 500];

    private static readonly string[] _pictureFormats = [ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP];

    public async Task<ArtistMatchesResult> FindMatchesAsync(
        Guid artistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return ArtistMatchesResult.Failed(ArtistLookupStatus.Disabled);
        }

        ArtistLookupRow? artist = await pictures.FindLookupAsync(artistId, cancellationToken);
        if (artist is null)
        {
            return ArtistMatchesResult.Failed(ArtistLookupStatus.ArtistNotFound);
        }

        int pageOffset = Math.Max(0, offset);
        int pageLimit = Math.Clamp(limit, 1, IArtistPictureLookupService.MaxMatchLimit);
        string name = "musicbrainz/search-" + ArtistLookupCache.Hash(
            onlineSettings.Current.MusicBrainzUrl,
            artist.Name.Trim().ToUpperInvariant(),
            pageOffset.ToString(CultureInfo.InvariantCulture),
            pageLimit.ToString(CultureInfo.InvariantCulture)) + ".json";
        MusicBrainzArtistPage? page = await cache.ReadAsync<MusicBrainzArtistPage>(name, cancellationToken);
        if (page is null)
        {
            OnlineResponse<MusicBrainzArtistPage> response =
                await musicBrainz.SearchAsync(artist.Name, pageOffset, pageLimit, cancellationToken);
            if (!response.IsFound)
            {
                return ArtistMatchesResult.Failed(ArtistLookupStatuses.Of(response.Status), response.RetryAfter);
            }

            page = response.Value;
            await cache.WriteAsync(name, page, cancellationToken);
        }

        return new ArtistMatchesResult(ArtistLookupStatus.Found, page.Artists, page.Total, artist.MusicBrainzArtistId);
    }

    public async Task<ArtistCandidatesResult> FindCandidatesAsync(
        Guid artistId,
        Guid? musicBrainzArtistId,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return ArtistCandidatesResult.Failed(ArtistLookupStatus.Disabled);
        }

        ArtistLookupRow? artist = await pictures.FindLookupAsync(artistId, cancellationToken);
        if (artist is null)
        {
            return ArtistCandidatesResult.Failed(ArtistLookupStatus.ArtistNotFound);
        }

        if ((musicBrainzArtistId ?? artist.MusicBrainzArtistId) is not { } chosen || chosen == Guid.Empty)
        {
            return ArtistCandidatesResult.Failed(ArtistLookupStatus.MusicBrainzArtistMissing);
        }

        if (!cache.IsAvailable)
        {
            // Candidates are only referenced through the cache.
            logger.LogWarning("The cache cannot be written; artist pictures cannot be looked up online");
            return ArtistCandidatesResult.Failed(ArtistLookupStatus.ProcessingUnavailable);
        }

        List<ArtistCandidateRecord> candidates = [];
        Source wikimedia = await FindWikimediaAsync(artistId, chosen, candidates, cancellationToken);
        Source fanart = await FindFanartTvAsync(artistId, chosen, candidates, cancellationToken);
        if (wikimedia.Status == OnlineStatus.Disabled || fanart.Status == OnlineStatus.Disabled)
        {
            return ArtistCandidatesResult.Failed(ArtistLookupStatus.Disabled);
        }

        if (candidates.Count == 0 && (wikimedia.Failed || fanart.Failed))
        {
            // A limit tells the admin to try again later; it wins over a service that cannot be reached.
            return wikimedia.Status == OnlineStatus.RateLimited || fanart.Status == OnlineStatus.RateLimited
                ? ArtistCandidatesResult.Failed(
                    ArtistLookupStatus.RateLimited,
                    Source.EarliestRetry(wikimedia, fanart))
                : ArtistCandidatesResult.Failed(ArtistLookupStatus.Unavailable);
        }

        foreach (ArtistCandidateRecord candidate in candidates)
        {
            if (!await cache.WriteAsync(CandidateName(candidate.Id), candidate, cancellationToken))
            {
                return ArtistCandidatesResult.Failed(ArtistLookupStatus.ProcessingUnavailable);
            }
        }

        return new ArtistCandidatesResult(
            ArtistLookupStatus.Found,
            [.. candidates.Select(candidate => candidate.ToCandidate())]);
    }

    public async Task<ArtistCandidatePreview> GetPreviewAsync(
        Guid artistId,
        string candidateId,
        int? size,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return ArtistCandidatePreview.Failed(ArtistLookupStatus.Disabled);
        }

        (ArtistLookupStatus status, ArtistCandidateRecord? candidate) =
            await FindCandidateAsync(artistId, candidateId, cancellationToken);
        if (candidate is null)
        {
            return ArtistCandidatePreview.Failed(status);
        }

        int snapped = PreviewSizes.FirstOrDefault(preview => preview >= (size ?? PreviewSizes[^1]), PreviewSizes[^1]);
        string prefix = "previews/" + ArtistLookupCache.Hash(candidate.PreviewUrl);
        if (cache.Open(PreviewName(prefix, snapped)) is { } cached)
        {
            return new ArtistCandidatePreview(ArtistLookupStatus.Found, cached);
        }

        if (!Uri.TryCreate(candidate.PreviewUrl, UriKind.Absolute, out Uri? url))
        {
            return ArtistCandidatePreview.Failed(ArtistLookupStatus.Unavailable);
        }

        // The list of candidates and the crop ask for the same picture at once, in several sizes: the first request
        // downloads and re-encodes it once, the others wait for it and take its previews from the cache.
        using (ArtistLookupCache.KeyHold hold = await cache.LockAsync(prefix, cancellationToken))
        {
            if (cache.Open(PreviewName(prefix, snapped)) is { } done)
            {
                return new ArtistCandidatePreview(ArtistLookupStatus.Found, done);
            }

            if (hold.Failure is { } failed)
            {
                return failed;
            }

            OnlineResponse<byte[]> download = await DownloadAsync(candidate.Provider, url, cancellationToken);
            ArtistLookupStatus encoded = download.IsFound
                ? await EncodePreviewsAsync(prefix, download.Value, cancellationToken)
                : ArtistLookupStatuses.OfPicture(download.Status);
            if (encoded != ArtistLookupStatus.Found)
            {
                var failure = ArtistCandidatePreview.Failed(encoded, download.RetryAfter);
                hold.Failure = failure;
                return failure;
            }
        }

        return cache.Open(PreviewName(prefix, snapped)) is { } preview
            ? new ArtistCandidatePreview(ArtistLookupStatus.Found, preview)
            : ArtistCandidatePreview.Failed(ArtistLookupStatus.ProcessingUnavailable);
    }

    public async Task<ArtistTakeOverResult> TakeOverAsync(
        Guid artistId,
        string candidateId,
        CoverCrop? crop,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return ArtistTakeOverResult.Failed(ArtistLookupStatus.Disabled);
        }

        (ArtistLookupStatus status, ArtistCandidateRecord? candidate) =
            await FindCandidateAsync(artistId, candidateId, cancellationToken);
        if (candidate is null)
        {
            return ArtistTakeOverResult.Failed(status);
        }

        OnlineResponse<Uri> address = await FullPictureUrlAsync(candidate, cancellationToken);
        if (!address.IsFound)
        {
            return ArtistTakeOverResult.Failed(ArtistLookupStatuses.OfPicture(address.Status), address.RetryAfter);
        }

        OnlineResponse<byte[]> download = await DownloadAsync(candidate.Provider, address.Value, cancellationToken);
        if (!download.IsFound)
        {
            return ArtistTakeOverResult.Failed(ArtistLookupStatuses.OfPicture(download.Status), download.RetryAfter);
        }

        var pictureId = Guid.CreateVersion7();
        ArtistPictureSaveResult saved;
        await using (MemoryStream content = new(download.Value, writable: false))
        {
            saved = await store.SaveAsync(pictureId, content, crop, cancellationToken);
        }

        switch (saved.Status)
        {
            case ArtistPictureSaveStatus.Saved:
                break;
            case ArtistPictureSaveStatus.Unavailable:
                return ArtistTakeOverResult.Failed(ArtistLookupStatus.ProcessingUnavailable);
            default:
                logger.LogWarning(
                    "The picture of {Provider} for the artist {ArtistId} is no usable JPEG, PNG or WebP picture",
                    candidate.Provider,
                    artistId);
                return ArtistTakeOverResult.Failed(ArtistLookupStatus.NoPicture);
        }

        ArtistPicture picture = new()
        {
            Id = pictureId,
            ArtistId = artistId,
            Kind = ArtistPictureKind.Online,
            CreatedAt = TruncateToMicroseconds(timeProvider.GetUtcNow()),
            Width = saved.Width,
            Height = saved.Height,
            Provider = candidate.Provider,
            MusicBrainzArtistId = candidate.MusicBrainzArtistId,
            Author = candidate.Author,
            License = candidate.License,
            LicenseUrl = candidate.LicenseUrl,
            SourceUrl = candidate.SourceUrl,
        };
        ArtistPictureReplacement replacement;
        try
        {
            replacement = await pictures.ReplaceAsync(picture, CancellationToken.None);
        }
        catch
        {
            store.Delete(pictureId);
            throw;
        }

        foreach (Guid replaced in replacement.ReplacedPictureIds)
        {
            store.Delete(replaced);
        }

        if (!replacement.Saved)
        {
            // The artist was removed during the download.
            store.Delete(pictureId);
            return ArtistTakeOverResult.Failed(ArtistLookupStatus.ArtistNotFound);
        }

        await pictures.RememberMusicBrainzArtistAsync(artistId, candidate.MusicBrainzArtistId, CancellationToken.None);
        await TakeOverAliasesAsync(artistId);
        await KeepOnePictureAsync(artistId, pictureId);
        return new ArtistTakeOverResult(ArtistLookupStatus.Found);
    }

    /// <summary>
    /// Makes the picture taken over the one picture of the artist: an uploaded picture in the data folder is removed,
    /// and if the artist has a folder of its own, the picture is written there as its picture file
    /// (<c>artist.webp</c>), the earlier one going to the trash. The record of the online picture stays in the data
    /// folder for its credit (author and license) and is shown itself only where the artist has no folder.
    /// </summary>
    private async Task KeepOnePictureAsync(Guid artistId, Guid pictureId)
    {
        if (await pictures.RemoveAsync(artistId, ArtistPictureKind.Uploaded, CancellationToken.None) is
            { RemovedPictureId: { } removed })
        {
            store.Delete(removed);
        }

        byte[]? content = null;
        await using (Stream? stored = store.Open(pictureId, CoverSizes.SnapStored(int.MaxValue)))
        {
            if (stored is not null)
            {
                using MemoryStream copy = new();
                await stored.CopyToAsync(copy, CancellationToken.None);
                content = copy.ToArray();
            }
        }

        if (content is null)
        {
            return;
        }

        ArtistPictureFolderStatus written = await folders.RestoreAsync(artistId, content, CancellationToken.None);
        logger.LogInformation(
            "The online picture of the artist {ArtistId} in the media folder: {Status}",
            artistId,
            written);
    }

    /// <summary>
    /// Whether the text can be the id of a candidate: 32 lower-case hexadecimal digits.
    /// </summary>
    internal static bool IsCandidateId(string? id)
    {
        return id is { Length: 32 } && id.All(
            character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
    }

    private bool IsEnabled => settings.Current.OnlineLookupEnabled;

    /// <summary>
    /// The MusicBrainz artist of the picture is the one of the artist now; its aliases (mostly from the cache of the
    /// lookup) become aliases of the artist. The picture is taken over in any case.
    /// </summary>
    private async Task TakeOverAliasesAsync(Guid artistId)
    {
        try
        {
            ArtistAliasLookupResult result = await aliasLookup.LookUpAsync(artistId, CancellationToken.None);
            if (result.Status != ArtistLookupStatus.Found)
            {
                logger.LogInformation(
                    "The aliases of the artist {ArtistId} were not taken from MusicBrainz: {Status}",
                    artistId,
                    result.Status);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The aliases of the artist {ArtistId} cannot be saved", artistId);
        }
    }

    private static string CandidateName(string candidateId)
    {
        return $"candidates/{candidateId}.json";
    }

    private static string PreviewName(string prefix, int size)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{size}.webp");
    }

    private static string NewCandidateId()
    {
        return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    }

    private async Task<(ArtistLookupStatus Status, ArtistCandidateRecord? Candidate)> FindCandidateAsync(
        Guid artistId,
        string candidateId,
        CancellationToken cancellationToken)
    {
        if (await pictures.FindLookupAsync(artistId, cancellationToken) is null)
        {
            return (ArtistLookupStatus.ArtistNotFound, null);
        }

        if (!IsCandidateId(candidateId))
        {
            return (ArtistLookupStatus.CandidateNotFound, null);
        }

        ArtistCandidateRecord? candidate =
            await cache.ReadAsync<ArtistCandidateRecord>(CandidateName(candidateId), cancellationToken);
        return candidate is not null && candidate.ArtistId == artistId && candidate.Id == candidateId
            ? (ArtistLookupStatus.Found, candidate)
            : (ArtistLookupStatus.CandidateNotFound, null);
    }

    private async Task<Source> FindWikimediaAsync(
        Guid artistId,
        Guid musicBrainzArtistId,
        List<ArtistCandidateRecord> candidates,
        CancellationToken cancellationToken)
    {
        OnlineResponse<MusicBrainzArtistDetails> loaded =
            await _details.LoadAsync(musicBrainzArtistId, cancellationToken);
        if (!loaded.IsFound)
        {
            return Source.Of(loaded);
        }

        MusicBrainzArtistDetails details = loaded.Value;

        if (details.WikidataItemId is not { } itemId)
        {
            return new Source(OnlineStatus.Found);
        }

        string imagesName = $"wikidata/images-{itemId}.json";
        string[]? fileNames = await cache.ReadAsync<string[]>(imagesName, cancellationToken);
        if (fileNames is null)
        {
            OnlineResponse<IReadOnlyList<string>> response =
                await wikidata.GetImageFileNamesAsync(itemId, cancellationToken);
            if (response.Status is not (OnlineStatus.Found or OnlineStatus.NotFound))
            {
                return Source.Of(response);
            }

            fileNames = [.. response.Value ?? []];
            await cache.WriteAsync(imagesName, fileNames, cancellationToken);
        }

        if (fileNames.Length == 0)
        {
            return new Source(OnlineStatus.Found);
        }

        OnlineResponse<WikimediaImage[]> images =
            await ImagesAsync(fileNames, IWikimediaCommonsClient.PreviewWidth, cancellationToken);
        if (!images.IsFound)
        {
            return Source.Of(images);
        }

        foreach (WikimediaImage image in images.Value)
        {
            if (image.ThumbnailUrl is not { } preview || !IsPicture(image.MimeType))
            {
                continue;
            }

            candidates.Add(new ArtistCandidateRecord(
                NewCandidateId(),
                artistId,
                ArtistPictureProvider.Wikimedia,
                musicBrainzArtistId,
                image.FileName,
                null,
                preview.AbsoluteUri,
                image.Width,
                image.Height,
                UntrustedText.PlainText(image.Artist, UntrustedText.MaxAuthorLength),
                UntrustedText.PlainText(image.LicenseShortName, UntrustedText.MaxLicenseLength),
                UntrustedText.HttpsUrl(image.LicenseUrl),
                UntrustedText.HttpsUrl(image.DescriptionUrl?.OriginalString)));
        }

        return new Source(OnlineStatus.Found);
    }

    private async Task<Source> FindFanartTvAsync(
        Guid artistId,
        Guid musicBrainzArtistId,
        List<ArtistCandidateRecord> candidates,
        CancellationToken cancellationToken)
    {
        if ((await keys.GetAsync(ExternalService.FanartTv, cancellationToken))?[ServiceKeyField.ApiKey]
            is not { Length: > 0 } apiKey)
        {
            // Without the key of the admin, fanart.tv is never asked and its cached answers are not used.
            return new Source(OnlineStatus.Found);
        }

        string name = $"fanarttv/pictures-{musicBrainzArtistId:N}.json";
        FanartTvPicture[]? found = await cache.ReadAsync<FanartTvPicture[]>(name, cancellationToken);
        if (found is null)
        {
            OnlineResponse<IReadOnlyList<FanartTvPicture>> response =
                await fanartTv.GetArtistPicturesAsync(musicBrainzArtistId, apiKey, cancellationToken);
            if (!response.IsFound)
            {
                return Source.Of(response);
            }

            found = [.. response.Value];
            await cache.WriteAsync(name, found, cancellationToken);
        }

        string source = string.Create(
            CultureInfo.InvariantCulture,
            $"https://fanart.tv/artist/{musicBrainzArtistId:D}");
        foreach (FanartTvPicture picture in found)
        {
            if (UntrustedText.HttpsUrl(picture.Url.OriginalString) is not { } url)
            {
                continue;
            }

            candidates.Add(new ArtistCandidateRecord(
                NewCandidateId(),
                artistId,
                ArtistPictureProvider.FanartTv,
                musicBrainzArtistId,
                null,
                url,
                url,
                null,
                null,
                null,
                null,
                null,
                source));
        }

        return new Source(OnlineStatus.Found);
    }

    /// <summary>
    /// The picture information of files on Commons, cached per file list and width.
    /// </summary>
    private async Task<OnlineResponse<WikimediaImage[]>> ImagesAsync(
        IReadOnlyList<string> fileNames,
        int width,
        CancellationToken cancellationToken)
    {
        string name = "commons/images-"
            + ArtistLookupCache.Hash([width.ToString(CultureInfo.InvariantCulture), .. fileNames]) + ".json";
        WikimediaImage[]? images = await cache.ReadAsync<WikimediaImage[]>(name, cancellationToken);
        if (images is not null)
        {
            return OnlineResponse<WikimediaImage[]>.Found(images);
        }

        OnlineResponse<IReadOnlyList<WikimediaImage>> response =
            await commons.GetImagesAsync(fileNames, width, cancellationToken);
        if (!response.IsFound)
        {
            return OnlineResponse<WikimediaImage[]>.Failed(response);
        }

        images = [.. response.Value];
        await cache.WriteAsync(name, images, cancellationToken);
        return OnlineResponse<WikimediaImage[]>.Found(images);
    }

    /// <summary>
    /// The address of the picture that is taken over: the thumbnail of the full width on Commons, the picture itself
    /// on fanart.tv.
    /// </summary>
    private async Task<OnlineResponse<Uri>> FullPictureUrlAsync(
        ArtistCandidateRecord candidate,
        CancellationToken cancellationToken)
    {
        if (candidate.Provider == ArtistPictureProvider.FanartTv)
        {
            return Uri.TryCreate(candidate.ImageUrl, UriKind.Absolute, out Uri? url)
                ? OnlineResponse<Uri>.Found(url)
                : OnlineResponse<Uri>.Failed(OnlineStatus.Unavailable);
        }

        if (candidate.FileName is not { } fileName)
        {
            return OnlineResponse<Uri>.Failed(OnlineStatus.Unavailable);
        }

        OnlineResponse<WikimediaImage[]> images =
            await ImagesAsync([fileName], IWikimediaCommonsClient.FullWidth, cancellationToken);
        if (!images.IsFound)
        {
            return OnlineResponse<Uri>.Failed(images);
        }

        // Commons no longer knows the file, or names no picture of it.
        return images.Value.FirstOrDefault()?.ThumbnailUrl is { } thumbnail
            ? OnlineResponse<Uri>.Found(thumbnail)
            : OnlineResponse<Uri>.Failed(OnlineStatus.NotFound);
    }

    private Task<OnlineResponse<byte[]>> DownloadAsync(
        ArtistPictureProvider provider,
        Uri url,
        CancellationToken cancellationToken)
    {
        return provider == ArtistPictureProvider.FanartTv
            ? fanartTv.DownloadAsync(url, cancellationToken)
            : commons.DownloadAsync(url, cancellationToken);
    }

    /// <summary>
    /// Re-encodes a downloaded picture into the preview sizes in the cache.
    /// </summary>
    private async Task<ArtistLookupStatus> EncodePreviewsAsync(
        string prefix,
        byte[] picture,
        CancellationToken cancellationToken)
    {
        string? contentType = ImageFormats.Detect(
            picture.AsSpan(0, Math.Min(picture.Length, ImageFormats.HeaderLength)));
        if (contentType is null || !_pictureFormats.Contains(contentType))
        {
            logger.LogWarning("A picture of the artist lookup is no JPEG, PNG or WebP picture");
            return ArtistLookupStatus.NoPicture;
        }

        CoverEncodeTarget[] targets =
        [
            .. PreviewSizes.Select(size => new CoverEncodeTarget(size, cache.CreateTemporaryPath(".webp"))),
        ];
        try
        {
            CoverEncodeStatus status;
            await using (MemoryStream content = new(picture, writable: false))
            {
                status = await encoder.EncodeAsync(content, contentType, targets, cancellationToken);
            }

            switch (status)
            {
                case CoverEncodeStatus.Unavailable:
                    return ArtistLookupStatus.ProcessingUnavailable;
                case CoverEncodeStatus.Failed:
                    logger.LogWarning("A picture of the artist lookup cannot be read");
                    return ArtistLookupStatus.NoPicture;
            }

            for (int index = 0; index < targets.Length; index++)
            {
                if (!cache.Commit(PreviewName(prefix, PreviewSizes[index]), targets[index].OutputPath))
                {
                    return ArtistLookupStatus.ProcessingUnavailable;
                }
            }

            return ArtistLookupStatus.Found;
        }
        finally
        {
            foreach (CoverEncodeTarget target in targets)
            {
                cache.DeleteTemporary(target.OutputPath);
            }
        }
    }

    private static bool IsPicture(string? mimeType)
    {
        // Commons renders other formats (e.g. SVG or TIFF) as PNG or JPEG thumbnails; the content decides later.
        return mimeType is null || mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
    }

    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
    {
        return new DateTimeOffset(value.UtcTicks - (value.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
    }

    /// <summary>
    /// How asking one service went, with the wait of a limit.
    /// </summary>
    private sealed record Source(OnlineStatus Status, TimeSpan? RetryAfter = null)
    {
        public bool Failed => Status is OnlineStatus.Unavailable or OnlineStatus.RateLimited;

        public static Source Of<T>(OnlineResponse<T> response)
        {
            return new Source(response.Status, response.RetryAfter);
        }

        /// <summary>
        /// The shortest wait of the sources that limit the requests: after it, one of them may be asked again;
        /// <c>null</c> if none named a wait.
        /// </summary>
        public static TimeSpan? EarliestRetry(params Source[] sources)
        {
            return sources
                .Where(source => source.Status == OnlineStatus.RateLimited)
                .Select(source => source.RetryAfter)
                .Min();
        }
    }
}
