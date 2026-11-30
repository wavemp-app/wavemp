using System.Text;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Images.Tests.Fakes;

/// <summary>
/// Synthetic pictures made with ffmpeg for the tests.
/// </summary>
internal static class TestPictures
{
    /// <summary>
    /// Text hidden in the metadata of <see cref="JpegWithCommentAsync"/>; a picture written anew must not contain it.
    /// </summary>
    public const string Secret = "SECRET-LOCATION-52.52N-13.40E";

    public static async Task<byte[]> CreateAsync(string folder, string extension, int width, int height)
    {
        string path = Path.Combine(folder, $"{Guid.NewGuid():N}.{extension}");
        await TestMediaGenerator.CreateImageAsync(path, width, height);
        return await File.ReadAllBytesAsync(path);
    }

    /// <summary>
    /// A JPEG picture with a comment segment that holds <see cref="Secret"/>, like metadata of a camera.
    /// </summary>
    public static async Task<byte[]> JpegWithCommentAsync(string folder, int width, int height)
    {
        byte[] jpeg = await CreateAsync(folder, "jpg", width, height);
        byte[] text = Encoding.ASCII.GetBytes(Secret);
        int length = text.Length + 2;
        byte[] segment = [0xFF, 0xFE, (byte)(length >> 8), (byte)(length & 0xFF), .. text];
        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }

    public static bool Contains(byte[] picture, string text)
    {
        return picture.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;
    }
}
