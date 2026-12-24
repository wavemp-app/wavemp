using System.Buffers.Binary;

namespace WaveMP.Core.CdRips.Audio;

/// <summary>
/// What a WAV file of a ripped track holds.
/// </summary>
public enum CdAudioWaveStatus
{
    /// <summary>
    /// Audio of a CD: uncompressed PCM, two channels of 16 bits at 44.1 kHz.
    /// </summary>
    CdAudio,

    /// <summary>
    /// No WAV file, or one whose chunks cannot be read.
    /// </summary>
    NotWave,

    /// <summary>
    /// A WAV file with other audio, e.g. compressed, mono, 24 bits or 48 kHz; a CD has none of these.
    /// </summary>
    NotCdAudio,
}

/// <summary>
/// The result of reading the header of a WAV file.
/// </summary>
/// <param name="Status">What the file holds.</param>
/// <param name="AudioBytes">
/// The bytes of audio in its chunk <c>data</c>; only with <see cref="CdAudioWaveStatus.CdAudio"/>.
/// </param>
public sealed record CdAudioWaveInfo(CdAudioWaveStatus Status, long AudioBytes = 0);

/// <summary>
/// Reads the chunks of a RIFF WAV file (<c>fmt </c> and <c>data</c>; other chunks are skipped) and tells whether it
/// holds the audio of a CD. A chunk <c>data</c> whose size is unknown (0 or <c>0xFFFFFFFF</c>, as some programs write
/// while they stream) or larger than the file counts up to the end of the file.
/// </summary>
public static class CdAudioWave
{
    private const ushort FormatPcm = 1;
    private const ushort FormatExtensible = 0xFFFE;
    private const int CdSampleRate = 44_100;
    private const int CdChannels = 2;
    private const int CdBitsPerSample = 16;

    /// <summary>
    /// Most chunks before the chunk <c>data</c> that are read.
    /// </summary>
    private const int MaxChunks = 64;

    public static CdAudioWaveInfo Read(string path)
    {
        using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Read(file);
    }

    public static CdAudioWaveInfo Read(Stream stream)
    {
        Span<byte> header = stackalloc byte[12];
        if (!TryRead(stream, header)
            || !header[..4].SequenceEqual("RIFF"u8)
            || !header[8..12].SequenceEqual("WAVE"u8))
        {
            return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
        }

        bool format = false;
        Span<byte> chunk = stackalloc byte[8];
        for (int count = 0; count < MaxChunks && TryRead(stream, chunk); count++)
        {
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            if (chunk[..4].SequenceEqual("fmt "u8))
            {
                if (size < 16 || size > 1024)
                {
                    return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
                }

                byte[] content = new byte[size + (size % 2)];
                if (!TryRead(stream, content))
                {
                    return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
                }

                if (!IsCdFormat(content.AsSpan(0, (int)size)))
                {
                    return new CdAudioWaveInfo(CdAudioWaveStatus.NotCdAudio);
                }

                format = true;
                continue;
            }

            if (chunk[..4].SequenceEqual("data"u8))
            {
                if (!format)
                {
                    return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
                }

                long remaining = stream.Length - stream.Position;
                long audio = size is 0 or uint.MaxValue || size > remaining ? remaining : size;
                return new CdAudioWaveInfo(CdAudioWaveStatus.CdAudio, audio - (audio % 4));
            }

            long skip = size + (size % 2);
            if (stream.Position + skip > stream.Length)
            {
                return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
            }

            stream.Seek(skip, SeekOrigin.Current);
        }

        return new CdAudioWaveInfo(CdAudioWaveStatus.NotWave);
    }

    private static bool IsCdFormat(ReadOnlySpan<byte> format)
    {
        ushort tag = BinaryPrimitives.ReadUInt16LittleEndian(format);
        if (tag == FormatExtensible)
        {
            // The sub format of WAVE_FORMAT_EXTENSIBLE starts with the format tag at byte 24.
            if (format.Length < 26)
            {
                return false;
            }

            tag = BinaryPrimitives.ReadUInt16LittleEndian(format[24..]);
        }

        return tag == FormatPcm
            && BinaryPrimitives.ReadUInt16LittleEndian(format[2..]) == CdChannels
            && BinaryPrimitives.ReadUInt32LittleEndian(format[4..]) == CdSampleRate
            && BinaryPrimitives.ReadUInt16LittleEndian(format[14..]) == CdBitsPerSample;
    }

    private static bool TryRead(Stream stream, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer[total..]);
            if (read == 0)
            {
                return false;
            }

            total += read;
        }

        return true;
    }
}
