using AwesomeAssertions;
using WaveMP.Core.Scanning.Moves;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Tests.Moves;

[TestFixture]
public class ReplacedFolderMovesTests
{
    private static readonly Guid _music = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid _videos = new("00000000-0000-0000-0000-00000000000b");

    [Test]
    public void Of_GoneFolderWhoseKeptSongsAllWentIntoOneFolder_IsAFolderMove()
    {
        TrackMove first = Move(_music, "Old", _music, "New/One.mp3");
        TrackMove second = Move(_music, "Old", _music, "New/Two.mp3");

        IReadOnlyList<ReplacedFilesMove> folders = ReplacedFolderMoves.Of(
            Moves(first, second),
            new HashSet<Guid> { first.TrackId, second.TrackId },
            new HashSet<(Guid, string)> { (_music, "Old") });

        folders.Should().Equal(ReplacedFilesMove.ForFolder(_music, "Old", _music, "New"));
    }

    [Test]
    public void Of_GoneFolderIntoAnotherSource_IsAFolderMoveIntoThatSource()
    {
        TrackMove move = Move(_music, "Old", _videos, "Clips/One.mkv");

        ReplacedFolderMoves.Of(
                Moves(move),
                new HashSet<Guid> { move.TrackId },
                new HashSet<(Guid, string)> { (_music, "Old") })
            .Should().Equal(ReplacedFilesMove.ForFolder(_music, "Old", _videos, "Clips"));
    }

    [Test]
    public void Of_SongsOfTheFolderWentIntoTwoFolders_IsNoMove()
    {
        TrackMove first = Move(_music, "Old", _music, "New/One.mp3");
        TrackMove second = Move(_music, "Old", _music, "Other/Two.mp3");

        ReplacedFolderMoves.Of(
                Moves(first, second),
                new HashSet<Guid> { first.TrackId, second.TrackId },
                new HashSet<(Guid, string)> { (_music, "Old") })
            .Should().BeEmpty();
    }

    [Test]
    public void Of_FolderThatStillExistsOrSongsThatWereNotKept_IsNoMove()
    {
        TrackMove stays = Move(_music, "Stays", _music, "New/One.mp3");
        TrackMove notKept = Move(_music, "Gone", _music, "New/Two.mp3");

        ReplacedFolderMoves.Of(
                Moves(stays, notKept),
                new HashSet<Guid> { stays.TrackId },
                new HashSet<(Guid, string)> { (_music, "Gone") })
            .Should().BeEmpty();
    }

    [Test]
    public void Of_OnlySongsThatWereKeptCount_TheOthersDoNotHoldTheMoveBack()
    {
        TrackMove kept = Move(_music, "Old", _music, "New/One.mp3");
        TrackMove notKept = Move(_music, "Old", _music, "Other/Two.mp3");

        ReplacedFolderMoves.Of(
                Moves(kept, notKept),
                new HashSet<Guid> { kept.TrackId },
                new HashSet<(Guid, string)> { (_music, "Old") })
            .Should().Equal(ReplacedFilesMove.ForFolder(_music, "Old", _music, "New"));
    }

    private static TrackMove Move(Guid oldSourceId, string oldFolder, Guid sourceId, string relativePath)
    {
        string fileName = relativePath[(relativePath.LastIndexOf('/') + 1)..];
        return new TrackMove(
            sourceId,
            relativePath,
            Guid.NewGuid(),
            Guid.NewGuid(),
            oldSourceId,
            oldFolder,
            oldFolder + "/" + fileName);
    }

    private static TrackMoves Moves(params TrackMove[] moves)
    {
        return new TrackMoves(
            moves,
            moves.Select(move => new VanishedTrack(
                move.TrackId,
                move.OldSourceId,
                move.OldDirectoryPath,
                [(move.FileId, move.OldRelativePath)])));
    }
}
