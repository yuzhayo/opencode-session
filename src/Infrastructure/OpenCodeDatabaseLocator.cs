using System.Diagnostics;

namespace opencodesessionlauncher;

internal static class OpenCodeDatabaseLocator
{
    public static string DiscoverDatabasePath()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/s");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add("opencode debug paths db");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Could not start OpenCode to discover its database path.");

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(30_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(
                "OpenCode did not report its database path within 30 seconds.");
        }

        var output = outputTask.GetAwaiter().GetResult().Trim();
        var error = errorTask.GetAwaiter().GetResult().Trim();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"OpenCode could not report its database path. {error}".Trim());
        }

        var path = output
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault()
            ?.Trim();

        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException(
                "OpenCode returned an empty database path.");
        }

        return Path.GetFullPath(path);
    }
}
