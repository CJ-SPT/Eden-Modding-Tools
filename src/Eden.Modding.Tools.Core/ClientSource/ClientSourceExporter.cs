using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Eden.Modding.Tools.Core;

public static class ClientSourceExporter
{
    public static async Task Export(
        string source,
        string output,
        string? pattern = null,
        Action<string>? report = null,
        CancellationToken cancellation = default
    )
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("Choose an original client archive or installation folder and a new output folder.");
        }
        string python = Environment.GetEnvironmentVariable("EDEN_PYTHON") ?? (OperatingSystem.IsWindows() ? "python" : "python3");
        ProcessStartInfo start = new(python)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add("-E");
        start.ArgumentList.Add("-X");
        start.ArgumentList.Add("utf8");
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "ClientSource", "DecompileClient.py"));
        start.ArgumentList.Add("--");
        start.ArgumentList.Add(Path.GetFullPath(source));
        start.ArgumentList.Add(Path.GetFullPath(output));
        if (!string.IsNullOrWhiteSpace(pattern))
        {
            start.ArgumentList.Add(pattern);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (Win32Exception error)
        {
            throw new IOException("Install Python 3.11 or later or set EDEN_PYTHON to the interpreter's executable.", error);
        }
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            while (await process.StandardOutput.ReadLineAsync(cancellation) is { } line)
            {
                report?.Invoke(line);
            }
            await process.WaitForExitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            await process.WaitForExitAsync();
            throw;
        }
        string errorText = (await stderr).Trim();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException(errorText.Length > 0 ? errorText : $"Python exited with code {process.ExitCode}.");
        }
    }
}
