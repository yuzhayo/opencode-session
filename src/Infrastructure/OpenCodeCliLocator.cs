using System.ComponentModel;
using System.Diagnostics;

namespace opencodesessionlauncher;

internal static class OpenCodeCliLocator
{
    private static readonly string[] CommandNames = ["opencode.cmd", "opencode.exe"];

    public static string? FindRunningDesktopCli()
    {
        var applicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(applicationData))
        {
            return null;
        }

        var stagingRoot = Path.Combine(applicationData, "ai.opencode.desktop", "cli") + Path.DirectorySeparatorChar;
        var processes = Process.GetProcessesByName("opencode-cli");
        try
        {
            foreach (var process in processes)
            {
                try
                {
                    var executable = process.MainModule?.FileName;
                    if (executable is not null
                        && executable.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase)
                        && File.Exists(executable))
                    {
                        return executable;
                    }
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException)
                {
                    // The process can exit between discovery and inspecting its executable.
                }
            }

            return null;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    public static IEnumerable<string> FindInstalledCommands()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var directory in GetCommandDirectories())
        {
            if (!Path.IsPathFullyQualified(directory))
            {
                continue;
            }

            foreach (var name in CommandNames)
            {
                var path = Path.Combine(directory, name);
                if (seen.Add(path) && File.Exists(path))
                {
                    yield return path;
                }
            }
        }
    }

    private static IEnumerable<string> GetCommandDirectories()
    {
        var applicationData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrWhiteSpace(applicationData))
        {
            yield return Path.Combine(applicationData, "npm");
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            yield return Path.Combine(programFiles, "nodejs");
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in path.Split(
                     Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return directory.Trim('"');
        }
    }
}
