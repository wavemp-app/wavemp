using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Runs <c>fpcalc</c> of Chromaprint (<see cref="GenreLookupOptions.FpcalcPath"/>) as a separate process, without a
/// shell: <c>fpcalc -json -length {seconds} {file}</c>, and reads its answer. The image contains it (Alpine package
/// <c>chromaprint</c>), because the ffmpeg of Alpine has no Chromaprint muxer. If the program cannot be started, it is
/// not tried again until the service restarts and the lookup goes on without identification by sound.
/// </summary>
internal sealed class FpcalcFingerprinter(
    IOptions<GenreLookupOptions> options,
    ILogger<FpcalcFingerprinter> logger) : IAudioFingerprinter
{
    private volatile bool _missing;

    public async Task<AudioFingerprint?> CreateAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        if (_missing)
        {
            return null;
        }

        GenreLookupOptions current = options.Value;
        ProcessStartInfo startInfo = new(current.FpcalcPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string argument in Arguments(fullPath, current.FingerprintLength))
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return Missing();
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return Missing();
        }

        process.StandardInput.Close();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(current.FingerprintTimeout);
        try
        {
            Task<string> error = process.StandardError.ReadToEndAsync(limit.Token);
            string output = await process.StandardOutput.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            await error;
            if (process.ExitCode != 0)
            {
                logger.LogInformation(
                    "fpcalc could not read {Path} (exit code {ExitCode})",
                    fullPath,
                    process.ExitCode);
                return null;
            }

            return Parse(output);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning("The fingerprint of {Path} took too long", fullPath);
            return null;
        }
    }

    /// <summary>
    /// The arguments of fpcalc for a file.
    /// </summary>
    internal static IReadOnlyList<string> Arguments(string fullPath, TimeSpan length)
    {
        int seconds = Math.Max(1, (int)Math.Ceiling(length.TotalSeconds));
        return ["-json", "-length", seconds.ToString(CultureInfo.InvariantCulture), fullPath];
    }

    /// <summary>
    /// The fingerprint of the JSON answer of fpcalc (<c>{"duration": 10.00, "fingerprint": "AQAA…"}</c>), or
    /// <c>null</c> if it has none.
    /// </summary>
    internal static AudioFingerprint? Parse(string output)
    {
        try
        {
            using var document = JsonDocument.Parse(output);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("fingerprint", out JsonElement fingerprint)
                || fingerprint.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(fingerprint.GetString())
                || !root.TryGetProperty("duration", out JsonElement duration)
                || !duration.TryGetDouble(out double seconds)
                || seconds <= 0)
            {
                return null;
            }

            return new AudioFingerprint(fingerprint.GetString()!.Trim(), TimeSpan.FromSeconds(seconds));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private AudioFingerprint? Missing()
    {
        if (!_missing)
        {
            _missing = true;
            logger.LogWarning(
                "fpcalc cannot be started; songs are not identified by their sound until the service restarts");
        }

        return null;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Already gone.
        }
    }
}
