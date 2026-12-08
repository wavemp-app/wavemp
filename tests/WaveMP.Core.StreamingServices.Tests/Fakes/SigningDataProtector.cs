using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.StreamingServices.Tests.Fakes;

/// <summary>
/// A stand-in for Data Protection: hides the bytes and signs them with the purpose, so a value protected for another
/// purpose, a changed value or one that was never protected fails like with the real keys.
/// </summary>
internal sealed class SigningDataProtector(string purpose = "") : IDataProtector
{
    private const byte Mask = 0x5A;

    public IDataProtector CreateProtector(string purpose1)
    {
        return new SigningDataProtector(purpose + "/" + purpose1);
    }

    public byte[] Protect(byte[] plaintext)
    {
        byte[] hidden = [.. plaintext.Select(value => (byte)(value ^ Mask))];
        return [.. Sign(hidden), .. hidden];
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        if (protectedData.Length < 32)
        {
            throw new CryptographicException("Not protected.");
        }

        byte[] hidden = protectedData[32..];
        if (!CryptographicOperations.FixedTimeEquals(protectedData.AsSpan(0, 32), Sign(hidden)))
        {
            throw new CryptographicException("Changed or protected for another purpose.");
        }

        return [.. hidden.Select(value => (byte)(value ^ Mask))];
    }

    private byte[] Sign(byte[] data)
    {
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(purpose), data);
    }
}
