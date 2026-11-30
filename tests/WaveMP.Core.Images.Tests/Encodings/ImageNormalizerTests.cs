using AwesomeAssertions;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Tests.Fakes;
using WaveMP.Core.Library.Covers;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Images.Tests.Encodings;

/// <summary>
/// Writes synthetic pictures anew with the real ffmpeg.
/// </summary>
[TestFixture]
[Category("Media")]
public class ImageNormalizerTests
{
    private TemporaryDirectory _folder = null!;
    private TestEncoders _encoders = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
        _encoders = new TestEncoders(_folder.Combine("data"));
    }

    [TearDown]
    public void TearDown()
    {
        _encoders.Dispose();
        _folder.Dispose();
    }

    [TestCase("png")]
    [TestCase("jpg")]
    public async Task NormalizeAsync_Picture_IsANewJpegThatFits(string extension)
    {
        byte[] picture = await TestPictures.CreateAsync(_folder.Path, extension, 640, 480);

        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync(picture, 320);

        result.Status.Should().Be(ImageNormalizeStatus.Normalized);
        ImageFormats.Detect(result.Content).Should().Be(ImageFormats.Jpeg);
        (await ImageProbe.GetSizeAsync(result.Content!)).Should().Be((320, 240));
    }

    [Test]
    public async Task NormalizeAsync_Square_CutsTheMiddle()
    {
        byte[] picture = await TestPictures.CreateAsync(_folder.Path, "png", 640, 480);

        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync(picture, 1000, square: true);

        (await ImageProbe.GetSizeAsync(result.Content!)).Should().Be((480, 480));
    }

    [Test]
    public async Task NormalizeAsync_Metadata_IsDropped()
    {
        byte[] picture = await TestPictures.JpegWithCommentAsync(_folder.Path, 320, 240);
        TestPictures.Contains(picture, TestPictures.Secret).Should().BeTrue();

        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync(picture, 2000);

        result.Status.Should().Be(ImageNormalizeStatus.Normalized);
        TestPictures.Contains(result.Content!, TestPictures.Secret).Should().BeFalse();
        TestPictures.Contains(result.Content!, "Lavc").Should().BeFalse();
        result.Content.Should().NotEqual(picture);
    }

    [Test]
    public async Task NormalizeAsync_NoPicture_IsAnUnsupportedFormat()
    {
        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync("<svg></svg>"u8.ToArray(), 100);

        result.Status.Should().Be(ImageNormalizeStatus.UnsupportedFormat);
    }

    [Test]
    public async Task NormalizeAsync_GifIsNoAcceptedFormat()
    {
        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync("GIF89a\u0001\u0000"u8.ToArray(), 100);

        result.Status.Should().Be(ImageNormalizeStatus.UnsupportedFormat);
    }

    [Test]
    public async Task NormalizeAsync_BrokenPicture_IsUnreadableAndLeavesNoFile()
    {
        byte[] picture = await TestPictures.CreateAsync(_folder.Path, "png", 64, 64);

        ImageNormalizeResult result = await _encoders.Normalizer.NormalizeAsync(picture[..40], 100);

        result.Status.Should().Be(ImageNormalizeStatus.Unreadable);
        Directory.EnumerateFiles(_encoders.Options.Value.TemporaryPath).Should().BeEmpty();
    }
}
