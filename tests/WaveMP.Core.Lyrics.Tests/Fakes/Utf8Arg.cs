using System.Text;
using NSubstitute;

namespace WaveMP.Core.Lyrics.Tests.Fakes;

/// <summary>
/// Argument matchers for the content of lyrics files, which the file store takes as bytes.
/// </summary>
internal static class Utf8Arg
{
    /// <summary>
    /// Any content.
    /// </summary>
    public static ref ReadOnlyMemory<byte> Any()
    {
        return ref Arg.Any<ReadOnlyMemory<byte>>();
    }

    /// <summary>
    /// The text as UTF-8 without byte order mark.
    /// </summary>
    public static ref ReadOnlyMemory<byte> Is(string text)
    {
        return ref Arg.Is<ReadOnlyMemory<byte>>(content => IsText(content, text));
    }

    private static bool IsText(ReadOnlyMemory<byte> content, string text)
    {
        return content.Span.SequenceEqual(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text));
    }
}
