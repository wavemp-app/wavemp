namespace WaveMP.Core.Metadata.Tags;

/// <summary>
/// A local file for TagLib# that the server itself may read while its tags are written: TagLib# opens files for
/// writing without sharing them (<see cref="FileShare.None"/>), which .NET on Linux turns into an exclusive lock that
/// fails while any other request of the server has the file open, e.g. a stream to a player or the scan of another
/// folder. The tags of a song that is playing somewhere could then not be written. Here the write shares reading, as
/// <see cref="Files.FileWriteAccess"/> assumes when it checks the file. Two writes of the same file never meet: the
/// server writes tags only while it holds the write lock of the library.
/// </summary>
internal sealed class SharedTagFile(string path) : TagLib.File.IFileAbstraction
{
    public string Name => path;

    public Stream ReadStream => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

    public Stream WriteStream => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);

    public void CloseStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Dispose();
    }
}
