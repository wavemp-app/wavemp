using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Images.Tests.Files;

/// <summary>
/// The checked copies of replaced pictures in a data folder of the test.
/// </summary>
[TestFixture]
public class ReplacedPictureArchiveTests
{
    private static readonly Guid _source = Guid.NewGuid();

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;
    private List<ReplacedPicture> _recorded = null!;
    private ReplacedPictureArchive _archive = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
        _recorded = [];
        IReplacedPictureRepository repository = Substitute.For<IReplacedPictureRepository>();
        repository.AddAsync(Arg.Any<IReadOnlyList<ReplacedPicture>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _recorded.AddRange(call.Arg<IReadOnlyList<ReplacedPicture>>());
                return Task.CompletedTask;
            });
        _archive = new ReplacedPictureArchive(
            repository,
            Microsoft.Extensions.Options.Options.Create(new LibraryImageOptions { RootPath = _data.Path }),
            TimeProvider.System,
            NullLogger<ReplacedPictureArchive>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task KeepAsync_ThenReadAsync_ReturnsThePictureByteForByte()
    {
        byte[] content = [.. Enumerable.Range(0, 5000).Select(value => (byte)value)];
        File.WriteAllBytes(_media.Combine("cover.png"), content);

        (await _archive.KeepAsync(_source, "Band", [_media.Combine("cover.png")])).Should().BeTrue();

        ReplacedPicture kept = _recorded.Should().ContainSingle().Subject;
        _archive.Exists(kept).Should().BeTrue();
        (await _archive.ReadAsync(kept)).Should().Equal(content);
        File.ReadAllBytes(_media.Combine("cover.png")).Should().Equal(content);
    }

    [Test]
    public async Task KeepAsync_SameNameTwice_KeepsBothUnderOwnNames()
    {
        _media.CreateDirectory("A");
        _media.CreateDirectory("B");
        File.WriteAllBytes(_media.Combine("A/cover.jpg"), [1]);
        File.WriteAllBytes(_media.Combine("B/COVER.jpg"), [2]);

        await _archive.KeepAsync(_source, "A", [_media.Combine("A/cover.jpg"), _media.Combine("B/COVER.jpg")]);

        _recorded.Select(picture => picture.CopyPath).Should().OnlyHaveUniqueItems();
        (await Task.WhenAll(_recorded.Select(picture => _archive.ReadAsync(picture))))
            .Select(content => content!.Single()).Should().Equal(1, 2);
    }

    [Test]
    public async Task ReadAsync_DamagedCopy_ReturnsNothing()
    {
        File.WriteAllBytes(_media.Combine("cover.png"), [1, 2, 3]);
        await _archive.KeepAsync(_source, string.Empty, [_media.Combine("cover.png")]);
        ReplacedPicture kept = _recorded.Single();
        string copy = Path.Combine(_data.Combine(LibraryImageOptions.ReplacedFolderName), kept.CopyPath);
        File.WriteAllBytes(copy, [1, 2, 4]);

        (await _archive.ReadAsync(kept)).Should().BeNull();
    }

    [Test]
    public async Task ReadAsync_PathOutsideTheCopies_ReturnsNothing()
    {
        File.WriteAllBytes(_data.Combine("secret.jpg"), [1]);
        ReplacedPicture outside = new()
        {
            Id = Guid.NewGuid(),
            SourceId = _source,
            DirectoryPath = string.Empty,
            FileName = "secret.jpg",
            CopyPath = "../secret.jpg",
            Size = 1,
            Sha256 = IReplacedPictureArchive.HashOf([1]),
            ReplacedAt = DateTimeOffset.UnixEpoch,
        };

        _archive.Exists(outside).Should().BeFalse();
        (await _archive.ReadAsync(outside)).Should().BeNull();
    }

    [Test]
    public async Task KeepAsync_MissingPicture_KeepsNothing()
    {
        File.WriteAllBytes(_media.Combine("cover.png"), [1]);

        bool kept = await _archive.KeepAsync(
            _source,
            string.Empty,
            [_media.Combine("cover.png"), _media.Combine("gone.png")]);

        kept.Should().BeFalse();
        _recorded.Should().BeEmpty();
        Directory.EnumerateFiles(_data.Path, "*", SearchOption.AllDirectories).Should().BeEmpty();
        File.ReadAllBytes(_media.Combine("cover.png")).Should().Equal(1);
    }
}
