using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Validations;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Settings of the server, for admins only. Each group of settings is a resource of its own.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/settings")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class SettingsController(
    ILibrarySettingsService librarySettings,
    ICacheSettingsService cacheSettings,
    ITranscodingSettingsService transcodingSettings,
    IBackupSettingsService backupSettings,
    IOnlineMetadataSettingsService onlineMetadataSettings,
    IArtistPictureSettingsService artistPictureSettings,
    IOrganizingSettingsService organizingSettings,
    ITrashSettingsService trashSettings,
    IImportFolderSettingsService importFolderSettings,
    ISearchServiceSettingsService searchServiceSettings,
    IServiceKeyService serviceKeys) : ControllerBase
{
    /// <summary>
    /// Returns the settings of the media library.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The library settings.</response>
    [HttpGet("library", Name = "GetLibrarySettings")]
    [ProducesResponseType<LibrarySettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<LibrarySettingsDto>> GetLibrarySettingsAsync(CancellationToken cancellationToken)
    {
        LibrarySettings settings = await librarySettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the media library. Missing or null values stay unchanged. A new scan interval, the file
    /// watcher and the placeholder genres apply at once (the placeholder genres to the whole library), the lists of
    /// extensions with the next scan.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings, normalized (e.g. extensions in lower case without dot).</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("library", Name = "UpdateLibrarySettings")]
    [Consumes("application/json")]
    [ProducesResponseType<LibrarySettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<LibrarySettingsDto>> UpdateLibrarySettingsAsync(
        UpdateLibrarySettingsDto request,
        CancellationToken cancellationToken)
    {
        LibrarySettingsResult result = await librarySettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (SettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the cache.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The cache settings.</response>
    [HttpGet("cache", Name = "GetCacheSettings")]
    [ProducesResponseType<CacheSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<CacheSettingsDto>> GetCacheSettingsAsync(CancellationToken cancellationToken)
    {
        CacheSettings settings = await cacheSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the cache. Missing or null values stay unchanged. A lower size limit cleans up the cache
    /// in the background at once.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("cache", Name = "UpdateCacheSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<CacheSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CacheSettingsDto>> UpdateCacheSettingsAsync(
        UpdateCacheSettingsDto request,
        CancellationToken cancellationToken)
    {
        CacheSettingsResult result = await cacheSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (CacheSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the transcoding.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The transcoding settings.</response>
    [HttpGet("transcoding", Name = "GetTranscodingSettings")]
    [ProducesResponseType<TranscodingSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<TranscodingSettingsDto>> GetTranscodingSettingsAsync(
        CancellationToken cancellationToken)
    {
        TranscodingSettings settings = await transcodingSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the transcoding. Missing or null values stay unchanged. New transcodes use the new
    /// values at once, running ones keep theirs; a change of the hardware acceleration starts a new detection of the
    /// graphics hardware in the background.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("transcoding", Name = "UpdateTranscodingSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<TranscodingSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<TranscodingSettingsDto>> UpdateTranscodingSettingsAsync(
        UpdateTranscodingSettingsDto request,
        CancellationToken cancellationToken)
    {
        TranscodingSettingsResult result = await transcodingSettings.UpdateAsync(
            request.ToCommand(),
            cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (TranscodingSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the database backups.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The backup settings.</response>
    [HttpGet("backup", Name = "GetBackupSettings")]
    [ProducesResponseType<BackupSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<BackupSettingsDto>> GetBackupSettingsAsync(CancellationToken cancellationToken)
    {
        BackupSettings settings = await backupSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the database backups. Missing or null values stay unchanged. A new time of day plans
    /// the daily backup again at once; a lower number of kept exports applies with the next export.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("backup", Name = "UpdateBackupSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<BackupSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<BackupSettingsDto>> UpdateBackupSettingsAsync(
        UpdateBackupSettingsDto request,
        CancellationToken cancellationToken)
    {
        BackupSettingsResult result = await backupSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (BackupSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the online search for album info (MusicBrainz and the Cover Art Archive).
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the online search.</response>
    [HttpGet("online-metadata", Name = "GetOnlineMetadataSettings")]
    [ProducesResponseType<OnlineMetadataSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<OnlineMetadataSettingsDto>> GetOnlineMetadataSettingsAsync(
        CancellationToken cancellationToken)
    {
        OnlineMetadataSettings settings = await onlineMetadataSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the online search for album info. Missing or null values stay unchanged; changes
    /// apply to the next request. While the search is off, WaveMP sends no request to either service.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field: <c>invalid_format</c>
    /// for an address that is not an absolute http or https address without query, <c>out_of_range</c>).</response>
    [HttpPatch("online-metadata", Name = "UpdateOnlineMetadataSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<OnlineMetadataSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<OnlineMetadataSettingsDto>> UpdateOnlineMetadataSettingsAsync(
        UpdateOnlineMetadataSettingsDto request,
        CancellationToken cancellationToken)
    {
        OnlineMetadataSettingsResult result =
            await onlineMetadataSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (OnlineMetadataSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the artist pictures from the internet. The API key of fanart.tv is never returned, only
    /// whether one is set; it is part of the settings of services (GetServiceKeys).
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the artist pictures.</response>
    [HttpGet("artist-pictures", Name = "GetArtistPictureSettings")]
    [ProducesResponseType<ArtistPictureSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<ArtistPictureSettingsDto>> GetArtistPictureSettingsAsync(
        CancellationToken cancellationToken)
    {
        ArtistPictureSettings settings = await artistPictureSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto(await FanartTvKeySetAsync(cancellationToken)));
    }

    /// <summary>
    /// Changes the settings of the artist pictures. Missing or null values stay unchanged. The API key of fanart.tv
    /// belongs to the settings of services (SaveServiceKey); <c>fanartTvApiKey</c> is kept for older clients, saves the
    /// key there, and an empty value removes it. Changes apply to the next request. While the online lookup is off,
    /// WaveMP sends no request for artist pictures to any service.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings, without the API key.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field:
    /// <c>invalid_format</c> for an API key that is not 1 to 64 letters or digits).</response>
    [HttpPatch("artist-pictures", Name = "UpdateArtistPictureSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<ArtistPictureSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ArtistPictureSettingsDto>> UpdateArtistPictureSettingsAsync(
        UpdateArtistPictureSettingsDto request,
        CancellationToken cancellationToken)
    {
        if (request.FanartTvApiKey is { } apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                // Nothing stored is fine: the key is removed either way.
                await serviceKeys.RemoveAsync(null, ExternalService.FanartTv, cancellationToken);
            }
            else
            {
                ServiceKeyResult saved = await serviceKeys.SaveAsync(
                    null,
                    ExternalService.FanartTv,
                    new Dictionary<ServiceKeyField, string?> { [ServiceKeyField.ApiKey] = apiKey },
                    cancellationToken);
                if (!saved.IsDone)
                {
                    ModelState.AddValidationError("fanartTvApiKey", ValidationErrorCodeDto.InvalidFormat);
                    return ValidationProblem();
                }
            }
        }

        ArtistPictureSettings settings =
            await artistPictureSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        return Ok(settings.ToDto(await FanartTvKeySetAsync(cancellationToken)));
    }

    private async Task<bool> FanartTvKeySetAsync(CancellationToken cancellationToken)
    {
        ServiceKeyState? state = await serviceKeys.GetAsync(null, ExternalService.FanartTv, cancellationToken);
        return state is not null && state.Status != ServiceKeyStatus.NotSet;
    }

    /// <summary>
    /// Returns the settings of the organization of the media files: the layout template and whether automatic
    /// organizing is on.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the organization.</response>
    [HttpGet("organizing", Name = "GetOrganizingSettings")]
    [ProducesResponseType<OrganizingSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<OrganizingSettingsDto>> GetOrganizingSettingsAsync(
        CancellationToken cancellationToken)
    {
        OrganizingSettings settings = await organizingSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the organization of the media files. Missing or null values stay unchanged. Saving a
    /// template moves no file, also while automatic organizing is on. A switch between a folder-based and a file-based
    /// template starts a library scan, which cleans the titles again from the stored tags. Switching automatic
    /// organizing off stops new moves; songs already queued stay until it is on again or the queue is cleared.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings, normalized (trimmed).</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field: <c>required</c>,
    /// <c>max_length</c>, <c>invalid_format</c> for a template that cannot be used; PreviewLayoutTemplate tells
    /// why).</response>
    [HttpPatch("organizing", Name = "UpdateOrganizingSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<OrganizingSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<OrganizingSettingsDto>> UpdateOrganizingSettingsAsync(
        UpdateOrganizingSettingsDto request,
        CancellationToken cancellationToken)
    {
        OrganizingSettingsResult result = await organizingSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (OrganizingSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(error.Field.ToJsonName(), error.Reason.ToCode(), max: error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the trash of the media folders.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the trash.</response>
    [HttpGet("trash", Name = "GetTrashSettings")]
    [ProducesResponseType<TrashSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<TrashSettingsDto>> GetTrashSettingsAsync(CancellationToken cancellationToken)
    {
        TrashSettings settings = await trashSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the trash of the media folders. Missing or null values stay unchanged. A shorter time in
    /// the trash applies with the next clean-up of the trash (job <c>trash-cleanup</c>).
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("trash", Name = "UpdateTrashSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<TrashSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<TrashSettingsDto>> UpdateTrashSettingsAsync(
        UpdateTrashSettingsDto request,
        CancellationToken cancellationToken)
    {
        TrashSettingsResult result = await trashSettings.UpdateAsync(request.ToCommand(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (TrashSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of the watched import folder.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the import folder.</response>
    [HttpGet("import-folder", Name = "GetImportFolderSettings")]
    [ProducesResponseType<ImportFolderSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<ImportFolderSettingsDto>> GetImportFolderSettingsAsync(
        CancellationToken cancellationToken)
    {
        ImportFolderSettings settings = await importFolderSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of the watched import folder. Missing or null values stay unchanged. The changes apply at
    /// once: the watcher looks into the folder again with the new settings.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field).</response>
    [HttpPatch("import-folder", Name = "UpdateImportFolderSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<ImportFolderSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ImportFolderSettingsDto>> UpdateImportFolderSettingsAsync(
        UpdateImportFolderSettingsDto request,
        CancellationToken cancellationToken)
    {
        ImportFolderSettingsResult result = await importFolderSettings.UpdateAsync(
            request.ToCommand(),
            cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (ImportFolderSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(
                error.Field.ToJsonName(),
                error.Reason.ToCode(),
                error.Minimum,
                error.Maximum);
        }

        return ValidationProblem();
    }

    /// <summary>
    /// Returns the settings of "Search on ...": the services on which songs and albums can be searched, in the order
    /// of the menu, each shown or hidden, with the own services of the admin.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The settings of the search on services.</response>
    [HttpGet("search-services", Name = "GetSearchServiceSettings")]
    [ProducesResponseType<SearchServiceSettingsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<SearchServiceSettingsDto>> GetSearchServiceSettingsAsync(
        CancellationToken cancellationToken)
    {
        SearchServiceSettings settings = await searchServiceSettings.GetAsync(cancellationToken);
        return Ok(settings.ToDto());
    }

    /// <summary>
    /// Changes the settings of "Search on ...". The list replaces the current one (its order is the order of the
    /// menu); a missing or null list stays unchanged. A default service the list leaves out follows the others,
    /// shown. The changes apply to the next search links.
    /// </summary>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed settings.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>, errors by field:
    /// <c>services[i]</c> <c>required</c> for an empty entry, <c>services[i].service</c> <c>duplicate</c> for a default
    /// service named twice, <c>services[i].name</c> <c>required</c> or <c>max_length</c> (max),
    /// <c>services[i].urlTemplate</c> <c>required</c>, <c>max_length</c> (max) or <c>invalid_format</c> for an
    /// address that is not an absolute http or https address with <c>{query}</c>, <c>services</c> <c>max_items</c>
    /// (max) for too many own services).</response>
    [HttpPatch("search-services", Name = "UpdateSearchServiceSettings")]
    [Consumes("application/json")]
    [ProducesResponseType<SearchServiceSettingsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<SearchServiceSettingsDto>> UpdateSearchServiceSettingsAsync(
        UpdateSearchServiceSettingsDto request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SearchServiceEntryDto?> entries = request.Services ?? [];
        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index] is null)
            {
                ModelState.AddValidationError($"services[{index}]", ValidationErrorCodeDto.Required);
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        SearchServiceSettingsResult result = await searchServiceSettings.UpdateAsync(
            request.ToCommand(),
            cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Settings.ToDto());
        }

        foreach (SearchServiceSettingsValidationError error in result.Errors)
        {
            ModelState.AddValidationError(error.ToJsonName(), error.Reason.ToCode(), max: error.Maximum);
        }

        return ValidationProblem();
    }
}
