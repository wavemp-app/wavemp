using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Metadata.Artists;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Scanning.Edits;

namespace WaveMP.Core.Scanning.Tests.Edits;

[TestFixture]
public class TrackMetadataBatchEditorTests
{
    private readonly Dictionary<Guid, TrackMetadata> _tracks = [];
    private ITrackMetadataEditor _single = null!;
    private TrackMetadataBatchEditor _editor = null!;

    [SetUp]
    public void SetUp()
    {
        _tracks.Clear();
        _single = Substitute.For<ITrackMetadataEditor>();
        _single.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => _tracks.GetValueOrDefault(call.Arg<Guid>()));
        _single.UpdateAsync(Arg.Any<Guid>(), Arg.Any<TagChanges>(), Arg.Any<CancellationToken>())
            .Returns(call => TrackMetadataResult.Success(_tracks[call.Arg<Guid>()]));
        _editor = new TrackMetadataBatchEditor(_single, NullLogger<TrackMetadataBatchEditor>.Instance);
    }

    [Test]
    public async Task PreviewAsync_CountsTheChangesOfTheEditableTracksOnly()
    {
        Guid rock = Add("Rock Song", genre: "Rock");
        Guid jazz = Add("Jazz Song", genre: "Jazz");
        Guid video = Add("Video", genre: "Rock", status: TrackMetadataStatus.NoAudio);
        var missing = Guid.CreateVersion7();

        TrackMetadataBatchPreview preview = await _editor.PreviewAsync(new TrackMetadataBatchRequest(
            [rock, missing, jazz, video, rock],
            new TagChanges { Genre = new TagChange<string?>("Jazz") }));

        preview.Tracks.Select(track => track.TrackId).Should().Equal(rock, jazz, video);
        preview.MissingCount.Should().Be(1);
        (preview.EditableCount, preview.NoAudioCount, preview.ChangedTrackCount).Should().Be((2, 1, 1));
        preview.Changes.Should().Equal(new TrackMetadataFieldChange(TrackMetadataBatchField.Genre, 1));
        preview.Values.Genre.Should().Be(SharedMetadataValue<string>.Different);
        await _single.DidNotReceiveWithAnyArgs().UpdateAsync(default, null!, default);
    }

    [Test]
    public async Task PreviewAsync_Numbered_GivesEachTrackItsNumberInTheSelection()
    {
        Guid first = Add("First", trackNumber: 2);
        Guid second = Add("Second", trackNumber: 2);
        Guid third = Add("Third");

        TrackMetadataBatchPreview preview = await _editor.PreviewAsync(new TrackMetadataBatchRequest(
            [third, first, second],
            TagChanges.None,
            NumberInSelectionOrder: true));

        preview.Tracks.Select(track => track.TrackNumber).Should().Equal(1, 2, 3);
        preview.Tracks.Select(track => track.ChangedFields.Count).Should().Equal(1, 0, 1);
        preview.Changes.Should().Equal(new TrackMetadataFieldChange(TrackMetadataBatchField.TrackNumber, 2));
    }

    [Test]
    public async Task UpdateAsync_WritesEachTrackOnlyWithTheFieldsItLacks()
    {
        Guid rock = Add("Rock Song", genre: "Rock", year: 2001);
        Guid jazz = Add("Jazz Song", genre: "Jazz", year: 2001);
        Guid locked = Add("Locked", genre: "Rock", status: TrackMetadataStatus.NotWritable);
        var missing = Guid.CreateVersion7();

        TrackMetadataBatchResult result = await _editor.UpdateAsync(new TrackMetadataBatchRequest(
            [rock, jazz, locked, missing],
            new TagChanges
            {
                Genre = new TagChange<string?>(" Jazz "),
                Year = new TagChange<int?>(2001),
                Title = new TagChange<string?>("Never for several tracks"),
            }));

        result.Items.Select(item => item.Outcome).Should().Equal(
            TrackMetadataBatchOutcome.Written,
            TrackMetadataBatchOutcome.Unchanged,
            TrackMetadataBatchOutcome.NotWritable,
            TrackMetadataBatchOutcome.NotFound);
        (result.WrittenCount, result.UnchangedCount, result.SkippedCount).Should().Be((1, 1, 2));
        result.Items[0].ChangedFields.Should().Equal(TrackMetadataBatchField.Genre);
        await _single.Received(1).UpdateAsync(
            rock,
            new TagChanges { Genre = new TagChange<string?>("Jazz") },
            Arg.Any<CancellationToken>());
        await _single.DidNotReceive().UpdateAsync(jazz, Arg.Any<TagChanges>(), Arg.Any<CancellationToken>());
        await _single.DidNotReceive().UpdateAsync(locked, Arg.Any<TagChanges>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateAsync_Numbered_WritesTheNumbersInSelectionOrder()
    {
        Guid first = Add("First", trackNumber: 1);
        Guid second = Add("Second", trackNumber: 2);
        var gone = Guid.CreateVersion7();

        await _editor.UpdateAsync(new TrackMetadataBatchRequest(
            [second, gone, first],
            TagChanges.None,
            NumberInSelectionOrder: true));

        await _single.Received(1).UpdateAsync(
            second,
            new TagChanges { TrackNumber = new TagChange<int?>(1) },
            Arg.Any<CancellationToken>());
        await _single.Received(1).UpdateAsync(
            first,
            new TagChanges { TrackNumber = new TagChange<int?>(2) },
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateAsync_FileTurnsReadOnlyWhileWriting_ReportsTheTrackAsNotWritable()
    {
        Guid song = Add("Song", genre: "Rock");
        _single.UpdateAsync(song, Arg.Any<TagChanges>(), Arg.Any<CancellationToken>())
            .Returns(TrackMetadataResult.Failure(TrackMetadataError.NotWritable));

        TrackMetadataBatchResult result = await _editor.UpdateAsync(new TrackMetadataBatchRequest(
            [song],
            new TagChanges { Genre = new TagChange<string?>("Pop") }));

        result.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new
            {
                TrackId = song,
                Outcome = TrackMetadataBatchOutcome.NotWritable,
                ChangedFields = Array.Empty<TrackMetadataBatchField>(),
            });
    }

    private Guid Add(
        string title,
        string? genre = null,
        int? year = null,
        int? trackNumber = null,
        TrackMetadataStatus status = TrackMetadataStatus.Editable)
    {
        var id = Guid.CreateVersion7();
        _tracks[id] = new TrackMetadata(
            id,
            status,
            status == TrackMetadataStatus.NoAudio ? null : $"{title}.mp3",
            title,
            "Band",
            "Album",
            "Band",
            year,
            trackNumber,
            null,
            genre,
            [new ArtistName("Band")],
            ["Band"]);
        return id;
    }
}
