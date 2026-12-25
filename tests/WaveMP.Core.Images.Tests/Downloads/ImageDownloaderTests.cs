using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.Images.Downloads;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Tests.Fakes;
using WaveMP.Core.Library.Covers;
using WaveMP.Testing.Files;
using WaveMP.Testing.Http;

namespace WaveMP.Core.Images.Tests.Downloads;

/// <summary>
/// Loads pictures from simulated web servers; no request leaves the process. Every failure looks the same.
/// </summary>
[TestFixture]
[Category("Media")]
public class ImageDownloaderTests
{
    private static byte[] _png = null!;

    private TemporaryDirectory _folder = null!;
    private TestEncoders _encoders = null!;
    private SimulatedWebHandler _web = null!;
    private ImageDownloadOptions _limits = null!;
    private ImageDownloader _downloader = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        using TemporaryDirectory folder = new();
        _png = await TestPictures.CreateAsync(folder.Path, "png", 64, 48);
    }

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
        _encoders = new TestEncoders(_folder.Path);
        _web = new SimulatedWebHandler();
        _limits = new ImageDownloadOptions();
        _downloader = new ImageDownloader(
            _web,
            _encoders.Normalizer,
            Microsoft.Extensions.Options.Options.Create(_limits),
            NullLogger<ImageDownloader>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _web.Dispose();
        _encoders.Dispose();
        _folder.Dispose();
    }

    [Test]
    public async Task DownloadAsync_Picture_IsLoadedUnchanged()
    {
        _web.On("https://covers.example.org/cover.png", _png, "image/png");

        ImageDownloadResult result = await _downloader.DownloadAsync("https://covers.example.org/cover.png");

        result.Succeeded.Should().BeTrue();
        result.Content.Should().Equal(_png);
        result.ContentType.Should().Be(ImageFormats.Png);
        SimulatedRequest request = _web.Requests.Should().ContainSingle().Subject;
        request.Headers.Should().NotContainKey("Cookie").And.NotContainKey("Authorization");
    }

    [Test]
    public async Task DownloadAsync_AddressOfWikimedia_SendsTheUserAgentItsPolicyAsksFor()
    {
        const string Address = "https://upload.wikimedia.org/wikipedia/commons/a/ab/Band.png";
        _web.On(Address, _png, "image/png");

        ImageDownloadResult result = await _downloader.DownloadAsync(Address);

        // Name, version and the public address of the project as contact; a generic agent gets 403 from Wikimedia.
        result.Succeeded.Should().BeTrue();
        _web.Requests.Should().ContainSingle().Which.Headers["User-Agent"].Should()
            .MatchRegex(@"^WaveMP/[0-9][^\s]* \( https://github\.com/wavemp-app/wavemp \)$");
    }

    [Test]
    public async Task DownloadAsync_WrongContentType_CountsTheContent()
    {
        _web.On("https://example.org/picture", _png, "text/html");

        (await _downloader.DownloadAsync("https://example.org/picture")).Succeeded.Should().BeTrue();
    }

    [TestCase("ftp://example.org/cover.png")]
    [TestCase("file:///etc/passwd")]
    [TestCase("javascript:alert(1)")]
    [TestCase("data:image/png;base64,AAAA")]
    [TestCase("/relative/cover.png")]
    [TestCase("https://user:secret@example.org/cover.png")]
    [TestCase("")]
    public async Task DownloadAsync_NoWebAddress_FailsWithoutARequest(string address)
    {
        _web.On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_png) });

        ImageDownloadResult result = await _downloader.DownloadAsync(address);

        result.Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().BeEmpty();
    }

    [TestCase("http://127.0.0.1/cover.png")]
    [TestCase("http://127.8.9.10/cover.png")]
    [TestCase("http://localhost/cover.png")]
    [TestCase("http://[::1]/cover.png")]
    [TestCase("http://[::ffff:127.0.0.1]/cover.png")]
    [TestCase("http://0.0.0.0/cover.png")]
    [TestCase("http://169.254.169.254/latest/meta-data")]
    [TestCase("http://[fe80::1]/cover.png")]
    [TestCase("http://[fd00:ec2::254]/latest/meta-data")]
    [TestCase("http://224.0.0.1/cover.png")]
    [TestCase("http://255.255.255.255/cover.png")]
    public async Task DownloadAsync_AddressOfTheServerOrTheLinkLocalNetwork_FailsWithoutARequest(string address)
    {
        _web.On(_ => true, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_png) });

        ImageDownloadResult result = await _downloader.DownloadAsync(address);

        result.Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().BeEmpty();
    }

    [TestCase("http://10.1.2.3/cover.png")]
    [TestCase("http://172.16.0.5/cover.png")]
    [TestCase("http://192.168.1.20/cover.png")]
    [TestCase("http://[fd12:3456::7]/cover.png")]
    public async Task DownloadAsync_AddressInTheLocalNetwork_FailsWithoutARequestByDefault(string address)
    {
        _web.On(address, _png, "image/png");

        (await _downloader.DownloadAsync(address)).Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().BeEmpty();
    }

    [TestCase("http://10.1.2.3/cover.png")]
    [TestCase("http://192.168.1.20/cover.png")]
    [TestCase("http://[fd12:3456::7]/cover.png")]
    public async Task DownloadAsync_AddressInTheLocalNetworkWhenAllowed_IsLoaded(string address)
    {
        _limits.AllowLocalNetwork = true;
        _web.On(address, _png, "image/png");

        (await _downloader.DownloadAsync(address)).Succeeded.Should().BeTrue();
    }

    [Test]
    public async Task DownloadAsync_RedirectIntoTheLocalNetwork_FailsByDefault()
    {
        Redirect("http://a.test/1", "http://192.168.1.1/cover.png");
        _web.On("http://192.168.1.1/cover.png", _png, "image/png");

        (await _downloader.DownloadAsync("http://a.test/1")).Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task DownloadAsync_RedirectToTheServerItself_Fails()
    {
        Redirect("http://a.test/1", "http://127.0.0.1:8080/api/v1/health");
        _web.On("http://127.0.0.1:8080/api/v1/health", _png, "image/png");

        (await _downloader.DownloadAsync("http://a.test/1")).Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task DownloadAsync_ThreeRedirects_AreFollowed()
    {
        Redirect("http://a.test/1", "http://a.test/2");
        Redirect("http://a.test/2", "/3");
        Redirect("http://a.test/3", "https://b.test/4");
        _web.On("https://b.test/4", _png, "image/png");

        (await _downloader.DownloadAsync("http://a.test/1")).Succeeded.Should().BeTrue();
        _web.Requests.Select(request => request.Url.AbsoluteUri)
            .Should().Equal("http://a.test/1", "http://a.test/2", "http://a.test/3", "https://b.test/4");
    }

    [Test]
    public async Task DownloadAsync_FourRedirects_Fail()
    {
        Redirect("http://a.test/1", "http://a.test/2");
        Redirect("http://a.test/2", "http://a.test/3");
        Redirect("http://a.test/3", "http://a.test/4");
        Redirect("http://a.test/4", "http://a.test/5");
        _web.On("http://a.test/5", _png, "image/png");

        (await _downloader.DownloadAsync("http://a.test/1")).Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().HaveCount(4);
    }

    [Test]
    public async Task DownloadAsync_RedirectToAnotherScheme_Fails()
    {
        Redirect("http://a.test/1", "file:///etc/passwd");

        (await _downloader.DownloadAsync("http://a.test/1")).Should().Be(ImageDownloadResult.Failed);
        _web.Requests.Should().ContainSingle();
    }

    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.NoContent)]
    public async Task DownloadAsync_NoSuccess_Fails(HttpStatusCode status)
    {
        _web.On("http://a.test/", _png, "image/png", status);

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_LargerThanTheLimit_Fails()
    {
        _limits.MaxBytes = _png.Length - 1;
        _web.On("http://a.test/", _png, "image/png");

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_LargerThanTheLimitWithoutLength_Fails()
    {
        _limits.MaxBytes = _png.Length - 1;
        _web.On(
            _ => true,
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new UnknownLengthStream(_png)),
            });

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_SlowerThanTheTimeout_Fails()
    {
        _limits.Timeout = TimeSpan.FromMilliseconds(200);
        _web.On(
            _ => true,
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new EndlessStream()) });

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_NoPicture_Fails()
    {
        _web.On("http://a.test/", "<html>login</html>"u8.ToArray(), "image/png");

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_PictureThatCannotBeDecoded_Fails()
    {
        _web.On("http://a.test/", _png[..40], "image/png");

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    [Test]
    public async Task DownloadAsync_ServerNotReachable_Fails()
    {
        _web.On(_ => true, _ => throw new HttpRequestException("Connection refused"));

        (await _downloader.DownloadAsync("http://a.test/cover.png")).Should().Be(ImageDownloadResult.Failed);
    }

    private void Redirect(string from, string to)
    {
        _web.On(
            url => url.AbsoluteUri == from,
            _ =>
            {
                HttpResponseMessage response = new(HttpStatusCode.Found);
                response.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
                return response;
            });
    }

    /// <summary>
    /// A body without a known length.
    /// </summary>
    private sealed class UnknownLengthStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    /// <summary>
    /// A body that never ends and delivers a byte now and then.
    /// </summary>
    private sealed class EndlessStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(50, cancellationToken);
            buffer.Span[0] = 0;
            return 1;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
