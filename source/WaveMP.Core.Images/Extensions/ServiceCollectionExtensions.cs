using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Downloads;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Moves;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Images.Upgrades;
using WaveMP.Core.Images.Usages;
using WaveMP.Core.Images.Versions;
using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Images.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// The key of the <see cref="HttpMessageHandler"/> that loads pictures from addresses (a keyed singleton), e.g.
    /// for tests that replace it with simulated web servers. Redirects are followed by the loader itself.
    /// </summary>
    public const string ImageDownloadHandlerKey = "image-downloads";

    /// <summary>
    /// Registers the pictures of the library: writing pictures anew, loading them from addresses (limits from the
    /// section <c>ImageDownloads</c>), writing covers of albums and songs next to the media files (settings from the
    /// section <c>LibraryImages</c>, copies of replaced pictures in the folder <c>library-images</c> of the data
    /// folder) and moving the covers of the data folder there. Needs <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>,
    /// <c>AddWaveMpMetadata</c>, <c>AddWaveMpScanning</c>, <c>AddWaveMpLibrary</c> and <c>AddWaveMpCache</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpLibraryImages(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<LibraryImageOptions>()
            .BindConfiguration(LibraryImageOptions.SectionName)
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
                options.RootPath = DataPaths.Resolve(
                    configuration,
                    provider.GetService<IHostEnvironment>(),
                    LibraryImageOptions.FolderName));
        services.AddOptions<ImageDownloadOptions>().BindConfiguration(ImageDownloadOptions.SectionName);

        // Redirects are followed by the downloader itself, so it counts them and checks every address; every connection
        // is checked once more after the name was resolved, so neither a redirect nor a name reaches the server itself.
        services.TryAddKeyedSingleton<HttpMessageHandler>(
            ImageDownloader.HandlerKey,
            (_, _) => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = false,
                UseCookies = false,
                Credentials = null,
                UseProxy = true,
                ConnectCallback = ImageDownloadTargets.ConnectAsync,
            });

        services.AddSingleton<IImageNormalizer, ImageNormalizer>();
        services.AddSingleton<IImageDownloader, ImageDownloader>();
        services.AddScoped<IReplacedPictureArchive, ReplacedPictureArchive>();
        services.AddScoped<IMediaFolderPictures, MediaFolderPictures>();
        services.AddScoped<IPictureVersions, PictureVersions>();
        services.AddScoped<ILibraryImageTargets, LibraryImageTargets>();
        services.AddScoped<ILibraryCoverService, LibraryCoverService>();
        services.AddScoped<ILibraryImageMover, LibraryImageMover>();
        services.AddScoped<ITrackOwnCoverService, TrackOwnCoverService>();
        services.AddScoped<IPictureUsageService, PictureUsageService>();
        services.AddScoped<AlbumPictureUpgrader>();
        return services;
    }
}
