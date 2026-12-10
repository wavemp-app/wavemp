using NSubstitute;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Lyrics.Tests.Fakes;

/// <summary>
/// A substituted archive of replaced lyrics that keeps every copy it is asked for, as with a writable data folder.
/// </summary>
internal static class KeepingLyricsFileArchive
{
    public static ILyricsFileArchive Create()
    {
        ILyricsFileArchive archive = Substitute.For<ILyricsFileArchive>();
        archive.KeepStoredAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<ReadOnlyMemory<byte>>())
            .Returns(call => new ReplacedLyricsFile
            {
                Id = Guid.NewGuid(),
                SourceId = call.ArgAt<Guid>(0),
                DirectoryPath = call.ArgAt<string>(1),
                FileName = call.ArgAt<string>(2),
                Origin = ReplacedLyricsOrigin.Database,
                CopyPath = "copy/" + call.ArgAt<string>(2),
                Size = call.ArgAt<ReadOnlyMemory<byte>>(3).Length,
                Sha256 = "hash",
                ReplacedAt = DateTimeOffset.UnixEpoch,
            });
        return archive;
    }
}
