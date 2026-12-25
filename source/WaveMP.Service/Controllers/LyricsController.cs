using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Lyrics.Downloads;
using WaveMP.Core.Lyrics.Lookups;
using WaveMP.Core.Lyrics.Searches;
using WaveMP.Core.Lyrics.Services;
using WaveMP.Core.Lyrics.Uploads;
using WaveMP.Core.Lyrics.Versions;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The lyrics of tracks: from the lyrics file with the base name of the track (Song.lrc, also enhanced LRC with word
/// timestamps), from lyrics downloaded from LRCLIB or from the tags of the track (synchronized lyrics such as ID3 SYLT
/// first, then unsynchronized ones such as ID3 USLT or the Vorbis comment LYRICS). Admins download lyrics from LRCLIB
/// per track while the download is switched on in the library settings, search LRCLIB themselves and choose the lyrics,
/// upload lyrics of their own (and publish them to LRCLIB), and see or forget the stored result of the last lookup of
/// a track. Before chosen, uploaded or restored lyrics replace a lyrics file, WaveMP copies the file into its data
/// folder (lyrics/replaced) and checks the copy byte by byte; admins list these earlier lyrics files and restore one.
/// Automatic processes (the download job, the song analysis, the scan) never replace a lyrics file.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/tracks/{id:guid}/lyrics")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class LyricsController(
    ILyricsService lyrics,
    ILyricsDownloader downloader,
    ILyricsLookupService lookups,
    ILyricsSearchService searches,
    ILyricsUploader uploader,
    ILyricsVersions versions) : ControllerBase
{
    /// <summary>
    /// The description of the Retry-After header of the 503 answers in the OpenAPI document.
    /// </summary>
    private const string LyricsRetryAfter = "Only with code `lyrics.rate_limited`: whole seconds (rounded up) "
        + "until LRCLIB may be asked again. Missing if LRCLIB names no wait.";

    /// <summary>
    /// Returns the lyrics of a track from the source of the highest priority that has lyrics: the lyrics file, then
    /// downloaded lyrics stored in the database, then the tags. Synchronized lyrics carry the start of every line (and
    /// of every word for word-synchronized lyrics) in milliseconds; static lyrics have no times.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The lyrics.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or has no lyrics (code
    /// <c>lyrics.not_found</c>).</response>
    [HttpGet(Name = "GetTrackLyrics")]
    [ProducesResponseType<LyricsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<LyricsDto>> GetTrackLyricsAsync(Guid id, CancellationToken cancellationToken)
    {
        return ToResponse(await lyrics.GetAsync(id, cancellationToken));
    }

    /// <summary>
    /// Downloads the lyrics of a track from LRCLIB, for admins only, and returns the lyrics the track has afterwards.
    /// LRCLIB is asked by title, artist, album and duration, then searched by title and artist, by the title without
    /// additions such as "(Remastered)" or "(Official Video)" and the main artist, and by the free-text search; a track
    /// without artist takes artist and title from its file name ("Artist - Title"). Synchronized lyrics are preferred.
    /// If no track of LRCLIB fits the duration, the plain lyrics of another version of the song (same title and artist)
    /// are taken, marked with <c>fromOtherVersion</c>. The lyrics are saved as lyrics file with the base name of the
    /// track if its folder is writable, otherwise in the database. Lyrics of the tags or the database are replaced; a
    /// lyrics file never is. Lyrics in the database that the download replaces, also when it finds none, are kept as a
    /// checked copy in the data folder first (ListTrackLyricsVersions). Requests to LRCLIB are spaced, so the answer
    /// may take a moment.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The lyrics of the track after the download.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>), LRCLIB has no lyrics for it (code
    /// <c>lyrics.download_not_found</c>) or lists it as instrumental (code <c>lyrics.instrumental</c>).</response>
    /// <response code="409">The download is switched off in the library settings (code
    /// <c>lyrics.download_disabled</c>) or the track has a lyrics file (code <c>lyrics.file_exists</c>).</response>
    /// <response code="503">LRCLIB cannot be reached, e.g. without an internet connection (code
    /// <c>lyrics.service_unavailable</c>), refuses requests for a while (code <c>lyrics.rate_limited</c>, with
    /// Retry-After if LRCLIB names a time), or the lyrics in the database to replace could not be copied into the data
    /// folder and checked (code <c>lyrics.backup_failed</c>); nothing was changed.</response>
    [HttpPost("download", Name = "DownloadTrackLyrics")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LyricsRetryAfter)]
    public async Task<ActionResult<LyricsDto>> DownloadTrackLyricsAsync(Guid id, CancellationToken cancellationToken)
    {
        LyricsDownloadResult result = await downloader.DownloadAsync(id, LyricsDownloadMode.Manual, cancellationToken);
        return await ToResponseAsync(id, result, cancellationToken);
    }

    /// <summary>
    /// Searches LRCLIB for the lyrics of a track, for admins only, so they can choose the lyrics themselves. LRCLIB is
    /// searched by title and artist, and by its free-text search if that finds nothing. Without parameters the title
    /// without additions and the main artist of the track are used (for a track without artist those of its file
    /// name); the answer names what was searched for. Only tracks with lyrics are returned, at most 20.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="title">The title to search for; empty for the title of the track.</param>
    /// <param name="artist">The artist to search for; missing for the artist of the track, empty to search by title
    /// only.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The tracks with lyrics, the best first.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The download is switched off in the library settings (code
    /// <c>lyrics.download_disabled</c>).</response>
    /// <response code="503">LRCLIB cannot be reached (code <c>lyrics.service_unavailable</c>) or refuses requests for a
    /// while (code <c>lyrics.rate_limited</c>, with Retry-After if LRCLIB names a time).</response>
    [HttpGet("online-matches", Name = "SearchTrackLyricsOnlineMatches")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsOnlineMatchesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LyricsRetryAfter)]
    public async Task<ActionResult<LyricsOnlineMatchesDto>> SearchTrackLyricsOnlineMatchesAsync(
        Guid id,
        [FromQuery] string? title,
        [FromQuery] string? artist,
        CancellationToken cancellationToken)
    {
        // Model binding turns an empty value into null, but an empty artist means searching by title only.
        string? searchedArtist = artist ?? (Request.Query.ContainsKey("artist") ? string.Empty : null);
        LyricsSearchResult result = await searches.SearchAsync(id, title, searchedArtist, cancellationToken);
        return result.Status switch
        {
            LyricsSearchStatus.Searched => Ok(result.ToDto()),
            LyricsSearchStatus.Disabled =>
                this.Problem(ProblemCodeDto.LyricsDownloadDisabled, StatusCodes.Status409Conflict),
            LyricsSearchStatus.RateLimited => this.RateLimited(ProblemCodeDto.LyricsRateLimited, result.RetryAfter),
            LyricsSearchStatus.Unavailable =>
                this.Problem(ProblemCodeDto.LyricsServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    /// <summary>
    /// Gives a track the lyrics of a track of LRCLIB an admin chose from the search, for admins only, and returns the
    /// lyrics the track has afterwards. They replace the lyrics file of the track, or are saved as lyrics file with its
    /// base name, or in the database if its folder is not writable. If the duration of the chosen track does not fit,
    /// only its plain lyrics are kept, marked with <c>fromOtherVersion</c>. A lyrics file or lyrics in the database
    /// that are replaced are kept as a checked copy in the data folder first (ListTrackLyricsVersions).
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The chosen track of LRCLIB.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The lyrics of the track afterwards.</response>
    /// <response code="400">The id of the chosen track is missing or invalid.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>), or the chosen track of LRCLIB does
    /// not exist or has no lyrics (code <c>lyrics.match_not_found</c>).</response>
    /// <response code="409">The download is switched off in the library settings (code
    /// <c>lyrics.download_disabled</c>) or the lyrics file of the track cannot be replaced (code
    /// <c>lyrics.file_not_writable</c>).</response>
    /// <response code="503">LRCLIB cannot be reached (code <c>lyrics.service_unavailable</c>), refuses requests for a
    /// while (code <c>lyrics.rate_limited</c>, with Retry-After if LRCLIB names a time), or the lyrics file or the
    /// lyrics in the database to replace could not be copied into the data folder and checked (code
    /// <c>lyrics.backup_failed</c>); nothing was changed.</response>
    [HttpPut("online-match", Name = "ChooseTrackLyricsOnlineMatch")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LyricsRetryAfter)]
    public async Task<ActionResult<LyricsDto>> ChooseTrackLyricsOnlineMatchAsync(
        Guid id,
        ChooseLyricsOnlineMatchDto request,
        CancellationToken cancellationToken)
    {
        LyricsDownloadResult result = await downloader.DownloadMatchAsync(id, request.MatchId, cancellationToken);
        return result.Outcome is LyricsDownloadOutcome.NotFound or LyricsDownloadOutcome.Instrumental
            ? this.Problem(ProblemCodeDto.LyricsMatchNotFound, StatusCodes.Status404NotFound)
            : await ToResponseAsync(id, result, cancellationToken);
    }

    /// <summary>
    /// Uploads lyrics of an admin for a track, as LRC text (with times) or plain text, and returns the lyrics the
    /// track has afterwards. They replace the lyrics file of the track, or are saved as lyrics file with its base name,
    /// or in the database if its folder is not writable. A lyrics file or lyrics in the database that are replaced are
    /// kept as a checked copy in the data folder first (ListTrackLyricsVersions). With <c>publish</c> they are then
    /// also published to LRCLIB (while the download is switched on), with the title, artists, album and duration of the
    /// track; LRCLIB first asks for a proof of work, so the answer may take a while. A failed publication keeps the
    /// saved lyrics and is named in <c>publication</c>.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The lyrics.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The lyrics of the track afterwards and what publishing did.</response>
    /// <response code="400">The text is missing, too long or has no line with text (field <c>text</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The lyrics file of the track cannot be replaced (code
    /// <c>lyrics.file_not_writable</c>).</response>
    /// <response code="503">The lyrics file or the lyrics in the database to replace could not be copied into the data
    /// folder and checked (code <c>lyrics.backup_failed</c>); nothing was changed.</response>
    [HttpPut(Name = "UploadTrackLyrics")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsUploadDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<LyricsUploadDto>> UploadTrackLyricsAsync(
        Guid id,
        UploadLyricsDto request,
        CancellationToken cancellationToken)
    {
        LyricsUploadResult result = await uploader.UploadAsync(id, request.Text, request.Publish, cancellationToken);
        switch (result.Outcome)
        {
            case LyricsUploadOutcome.Empty:
                ModelState.AddValidationError("text", ValidationErrorCodeDto.Required);
                return ValidationProblem();
            case LyricsUploadOutcome.FileNotWritable:
                return this.Problem(ProblemCodeDto.LyricsFileNotWritable, StatusCodes.Status409Conflict);
            case LyricsUploadOutcome.BackupFailed:
                return this.Problem(ProblemCodeDto.LyricsBackupFailed, StatusCodes.Status503ServiceUnavailable);
            case LyricsUploadOutcome.TrackNotFound:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
        }

        LyricsResult saved = await lyrics.GetAsync(id, cancellationToken);
        if (!saved.IsFound)
        {
            return saved.Status == LyricsStatus.TrackNotFound
                ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
                : this.Problem(ProblemCodeDto.LyricsNotFound, StatusCodes.Status404NotFound);
        }

        return Ok(new LyricsUploadDto
        {
            Lyrics = saved.Lyrics.ToDto(),
            Publication = result.Publication.ToDto(),
        });
    }

    /// <summary>
    /// Lists the earlier lyrics of a track, for admins only: the lyrics files with the base name of the track in its
    /// folder (any case of the name and of the extension lrc) that chosen, uploaded or restored lyrics replaced, and
    /// the lyrics of the track stored in the database (its folder was not writable) that other lyrics or a download
    /// replaced (<c>origin</c> <c>Database</c>), the latest first. WaveMP wrote each into its data folder and checked
    /// the copy byte by byte before it replaced them. Copies that are gone are left out; the one with the content of
    /// the current lyrics (the lyrics file, otherwise the lyrics in the database) is marked.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="offset">Number of earlier lyrics files to skip.</param>
    /// <param name="limit">Maximum number of earlier lyrics files of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of earlier lyrics files.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("versions", Name = "ListTrackLyricsVersions")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<PageDto<LyricsVersionDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<LyricsVersionDto>>> ListTrackLyricsVersionsAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        IReadOnlyList<LyricsVersion>? list = await versions.ListAsync(id, cancellationToken);
        return list is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(list.ToPageDto(offset, limit));
    }

    /// <summary>
    /// Restores earlier lyrics of a track (ListTrackLyricsVersions) unchanged, byte for byte, as its lyrics file, for
    /// admins only, and returns the lyrics the track has afterwards. This is a replacement like an upload: the current
    /// lyrics file or the current lyrics in the database are copied into the data folder and checked first, so they
    /// show up as earlier lyrics and can be restored in turn. The copy that is restored stays in the data folder. If
    /// the folder of the track is no longer writable and it has no lyrics file, the lyrics are saved in the
    /// database.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="versionId">Id of the earlier lyrics file.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The lyrics of the track afterwards.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>), the earlier lyrics file does not
    /// belong to it or its copy is gone (code <c>lyrics.version_not_found</c>), or the restored file has no line with
    /// text (code <c>lyrics.not_found</c>).</response>
    /// <response code="409">The lyrics file of the track cannot be replaced (code
    /// <c>lyrics.file_not_writable</c>).</response>
    /// <response code="422">The copy of the earlier lyrics file is damaged (code
    /// <c>lyrics.version_damaged</c>).</response>
    /// <response code="503">The current lyrics file or the current lyrics in the database could not be copied into the
    /// data folder and checked (code <c>lyrics.backup_failed</c>); nothing was changed.</response>
    [HttpPost("versions/{versionId:guid}/restorations", Name = "RestoreTrackLyricsVersion")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<LyricsDto>> RestoreTrackLyricsVersionAsync(
        Guid id,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        return await versions.RestoreAsync(id, versionId, cancellationToken) switch
        {
            LyricsVersionRestoreStatus.Restored => ToResponse(await lyrics.GetAsync(id, cancellationToken)),
            LyricsVersionRestoreStatus.VersionNotFound =>
                this.Problem(ProblemCodeDto.LyricsVersionNotFound, StatusCodes.Status404NotFound),
            LyricsVersionRestoreStatus.VersionDamaged =>
                this.Problem(ProblemCodeDto.LyricsVersionDamaged, StatusCodes.Status422UnprocessableEntity),
            LyricsVersionRestoreStatus.FileNotWritable =>
                this.Problem(ProblemCodeDto.LyricsFileNotWritable, StatusCodes.Status409Conflict),
            LyricsVersionRestoreStatus.BackupFailed =>
                this.Problem(ProblemCodeDto.LyricsBackupFailed, StatusCodes.Status503ServiceUnavailable),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    /// <summary>
    /// The answer to a download: the lyrics the track has afterwards, or the problem.
    /// </summary>
    private async Task<ActionResult<LyricsDto>> ToResponseAsync(
        Guid id,
        LyricsDownloadResult result,
        CancellationToken cancellationToken)
    {
        switch (result.Outcome)
        {
            case LyricsDownloadOutcome.SavedToFile or LyricsDownloadOutcome.SavedToDatabase:
                return ToResponse(await lyrics.GetAsync(id, cancellationToken));
            case LyricsDownloadOutcome.NotFound:
                return this.Problem(ProblemCodeDto.LyricsDownloadNotFound, StatusCodes.Status404NotFound);
            case LyricsDownloadOutcome.Instrumental:
                return this.Problem(ProblemCodeDto.LyricsInstrumental, StatusCodes.Status404NotFound);
            case LyricsDownloadOutcome.Disabled:
                return this.Problem(ProblemCodeDto.LyricsDownloadDisabled, StatusCodes.Status409Conflict);
            case LyricsDownloadOutcome.LyricsFileExists or LyricsDownloadOutcome.NotNeeded:
                return this.Problem(ProblemCodeDto.LyricsFileExists, StatusCodes.Status409Conflict);
            case LyricsDownloadOutcome.FileNotWritable:
                return this.Problem(ProblemCodeDto.LyricsFileNotWritable, StatusCodes.Status409Conflict);
            case LyricsDownloadOutcome.BackupFailed:
                return this.Problem(ProblemCodeDto.LyricsBackupFailed, StatusCodes.Status503ServiceUnavailable);
            case LyricsDownloadOutcome.RateLimited:
                return this.RateLimited(ProblemCodeDto.LyricsRateLimited, result.RetryAfter);
            case LyricsDownloadOutcome.Unavailable:
                return this.Problem(ProblemCodeDto.LyricsServiceUnavailable, StatusCodes.Status503ServiceUnavailable);
            default:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
        }
    }

    /// <summary>
    /// Returns the stored result of the last lookup of the lyrics of a track in LRCLIB, for admins only. The download
    /// job looks up a track whose lookup found no lyrics (not found or instrumental) again after a wait (configuration
    /// <c>Lyrics__LookUpAgainAfter</c>), or at once once the result is forgotten.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The result of the last lookup.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or has no stored result (code
    /// <c>lyrics.lookup_not_found</c>).</response>
    [HttpGet("lookup", Name = "GetTrackLyricsLookup")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<LyricsLookupDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<LyricsLookupDto>> GetTrackLyricsLookupAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        LyricsLookupResult result = await lookups.GetAsync(id, cancellationToken);
        if (result.IsFound)
        {
            return Ok(result.Lookup.ToDto());
        }

        return result.Status == LyricsLookupStatus.TrackNotFound
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : this.Problem(ProblemCodeDto.LyricsLookupNotFound, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Forgets the stored result of the lookup of the lyrics of a track in LRCLIB if it found no lyrics (not found or
    /// instrumental), for admins only. The next run of the download job (<c>lyrics-download</c>) then looks the track
    /// up again at once instead of after the wait. Results that found lyrics are kept.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The result is forgotten.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or has no stored result (code
    /// <c>lyrics.lookup_not_found</c>).</response>
    /// <response code="409">The lookup found lyrics or the track already had lyrics (code
    /// <c>lyrics.lookup_found_lyrics</c>).</response>
    [HttpDelete("lookup", Name = "DeleteTrackLyricsLookup")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteTrackLyricsLookupAsync(Guid id, CancellationToken cancellationToken)
    {
        return await lookups.ForgetAsync(id, cancellationToken) switch
        {
            LyricsLookupForgetOutcome.Forgotten => NoContent(),
            LyricsLookupForgetOutcome.FoundLyrics =>
                this.Problem(ProblemCodeDto.LyricsLookupFoundLyrics, StatusCodes.Status409Conflict),
            LyricsLookupForgetOutcome.NotLookedUp =>
                this.Problem(ProblemCodeDto.LyricsLookupNotFound, StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    private ActionResult<LyricsDto> ToResponse(LyricsResult result)
    {
        return result.Status switch
        {
            LyricsStatus.Found when result.IsFound => Ok(result.Lyrics.ToDto()),
            LyricsStatus.TrackNotFound => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.LyricsNotFound, StatusCodes.Status404NotFound),
        };
    }
}
