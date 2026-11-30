using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WaveMP.Core.Caching.Extensions;
using WaveMP.Core.Caching.Images;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Options;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Images.Tests.Fakes;

/// <summary>
/// The real converter of pictures with ffmpeg, as the application registers it.
/// </summary>
internal sealed class TestEncoders : IDisposable
{
    private readonly ServiceProvider _services;

    public TestEncoders(string dataPath)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATA_PATH"] = dataPath,
                ["Caching:FfmpegPath"] = FfmpegTool.FfmpegPath,
            })
            .Build();
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddWaveMpCaching();
        _services = services.BuildServiceProvider();
        Encoder = _services.GetRequiredService<ICoverImageEncoder>();
        Options = Microsoft.Extensions.Options.Options.Create(
            new LibraryImageOptions { RootPath = Path.Combine(dataPath, LibraryImageOptions.FolderName) });
        Normalizer = new ImageNormalizer(Encoder, Options, NullLogger<ImageNormalizer>.Instance);
    }

    public ICoverImageEncoder Encoder { get; }

    public IOptions<LibraryImageOptions> Options { get; }

    public IImageNormalizer Normalizer { get; }

    public void Dispose()
    {
        _services.Dispose();
    }
}
