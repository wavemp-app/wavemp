namespace WaveMP.Service.Extensions;

public static class HttpRequestExtensions
{
    private const int BufferSize = 81_920;

    /// <summary>
    /// Reads the body of the request into memory, or returns <c>null</c> as soon as it is longer than
    /// <paramref name="maxBytes"/>; a body without Content-Length (chunked) is checked while reading.
    /// </summary>
    public static async Task<byte[]?> ReadLimitedBodyAsync(
        this HttpRequest request,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        using MemoryStream content = new();
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > maxBytes)
            {
                return null;
            }

            content.Write(buffer, 0, read);
        }

        return content.ToArray();
    }
}
