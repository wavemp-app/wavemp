using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.ServiceKeys.Tests.Fakes;

/// <summary>
/// A stand-in for Data Protection that reverses the bytes behind a marker and fails for data it did not protect, so
/// tests see that only protected values are stored. <see cref="Purposes"/> records the purposes asked for.
/// </summary>
internal sealed class ReversingDataProtector : IDataProtector
{
    private static readonly byte[] _marker = [0x57, 0x4d, 0x50];

    public List<string> Purposes { get; } = [];

    public IDataProtector CreateProtector(string purpose)
    {
        Purposes.Add(purpose);
        return this;
    }

    public byte[] Protect(byte[] plaintext)
    {
        return [.. _marker, .. plaintext.Reverse()];
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        if (protectedData.Length < _marker.Length || !protectedData.AsSpan(0, _marker.Length).SequenceEqual(_marker))
        {
            throw new CryptographicException("Not protected.");
        }

        return [.. protectedData.Skip(_marker.Length).Reverse()];
    }
}
