using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;

namespace WaveMP.Core.Settings.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the server settings: the store, the snapshots of the groups, the library settings, the cache
    /// settings, the transcoding settings, the backup settings, the settings of the online search for album info,
    /// the settings of the artist pictures, the settings of the organization of the media files, the settings of
    /// the trash, the settings of the import folder and the settings of the search on services.
    /// Needs the repositories of <c>AddWaveMpData</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpSettings(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<ISettingsStore, SettingsStore>();
        services.AddSingleton<SettingsSnapshot<LibrarySettings>>();
        services.AddSingleton<ISettingsSnapshot<LibrarySettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<LibrarySettings>>());
        services.AddScoped<ILibrarySettingsService, LibrarySettingsService>();
        services.AddSingleton<SettingsSnapshot<CacheSettings>>();
        services.AddSingleton<ISettingsSnapshot<CacheSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<CacheSettings>>());
        services.AddScoped<ICacheSettingsService, CacheSettingsService>();
        services.AddSingleton<SettingsSnapshot<TranscodingSettings>>();
        services.AddSingleton<ISettingsSnapshot<TranscodingSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<TranscodingSettings>>());
        services.AddScoped<ITranscodingSettingsService, TranscodingSettingsService>();
        services.AddSingleton<SettingsSnapshot<BackupSettings>>();
        services.AddSingleton<ISettingsSnapshot<BackupSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<BackupSettings>>());
        services.AddScoped<IBackupSettingsService, BackupSettingsService>();
        services.AddSingleton<SettingsSnapshot<OnlineMetadataSettings>>();
        services.AddSingleton<ISettingsSnapshot<OnlineMetadataSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<OnlineMetadataSettings>>());
        services.AddScoped<IOnlineMetadataSettingsService, OnlineMetadataSettingsService>();
        services.AddSingleton<SettingsSnapshot<ArtistPictureSettings>>();
        services.AddSingleton<ISettingsSnapshot<ArtistPictureSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<ArtistPictureSettings>>());
        services.AddScoped<IArtistPictureSettingsService, ArtistPictureSettingsService>();
        services.AddSingleton<SettingsSnapshot<OrganizingSettings>>();
        services.AddSingleton<ISettingsSnapshot<OrganizingSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<OrganizingSettings>>());
        services.AddScoped<IOrganizingSettingsService, OrganizingSettingsService>();
        services.AddSingleton<SettingsSnapshot<TrashSettings>>();
        services.AddSingleton<ISettingsSnapshot<TrashSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<TrashSettings>>());
        services.AddScoped<ITrashSettingsService, TrashSettingsService>();
        services.AddSingleton<SettingsSnapshot<ImportFolderSettings>>();
        services.AddSingleton<ISettingsSnapshot<ImportFolderSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<ImportFolderSettings>>());
        services.AddScoped<IImportFolderSettingsService, ImportFolderSettingsService>();
        services.AddSingleton<SettingsSnapshot<SearchServiceSettings>>();
        services.AddSingleton<ISettingsSnapshot<SearchServiceSettings>>(provider =>
            provider.GetRequiredService<SettingsSnapshot<SearchServiceSettings>>());
        services.AddScoped<ISearchServiceSettingsService, SearchServiceSettingsService>();

        return services;
    }
}
