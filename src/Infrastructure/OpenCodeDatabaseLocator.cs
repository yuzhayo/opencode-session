using System.ComponentModel;
using System.Diagnostics;

namespace opencodesessionlauncher;

/// <summary>
/// Resolves the OpenCode database path by asking the OpenCode CLI.
/// <para>
/// The CLI is located explicitly instead of trusting the ambient <c>PATH</c>:
/// the launcher can run without the npm global directory on <c>PATH</c>, and an
/// unrelated <c>opencode</c> earlier on <c>PATH</c> can report nothing. Every
/// candidate is queried and its output validated before it is accepted.
/// </para>
/// </summary>
internal static class OpenCodeDatabaseLocator
{
    private const int DiscoveryTimeoutMilliseconds = 30_000;

    public static string DiscoverDatabasePath()
    {
        var attempts = new List<string>();

        foreach (var commandPath in EnumerateCommandCandidates())
        {
            if (!File.Exists(commandPath))
            {
                continue;
            }

            if (TryQueryDatabasePath(commandPath, out var databasePath, out var error))
            {
                return databasePath;
            }

            attempts.Add(string.IsNullOrWhiteSpace(error)
                ? commandPath
                : $"{commandPath} ({error})");
        }

        // Last resort: the standard OpenCode data location, used only when the
        // file actually exists. Keeps the feature working when the CLI cannot be
        // located at all, without inventing a path that is not there.
        var defaultPath = GetDefaultDatabasePath();
        if (defaultPath is not null)
        {
            return defaultPath;
        }

        var detail = attempts.Count == 0
            ? "no OpenCode command was found on PATH or in the known install locations"
            : string.Join("; ", attempts);

        throw new InvalidOperationException(
            $"OpenCode could not report its database path. Tried: {detail}");
    }

    private static IEnumerable<string> EnumerateCommandCandidates()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var applicationData = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData);
        if (TryAddCandidate(seen, applicationData, "npm", "opencode.cmd", out var npmCommand))
        {
            yield return npmCommand;
        }

        var programFiles = Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles);
        if (TryAddCandidate(seen, programFiles, "nodejs", "opencode.cmd", out var nodeCommand))
        {
            yield return nodeCommand;
        }

        var pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            yield break;
        }

        foreach (var directory in pathValue.Split(
                     Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (TryAddCandidate(seen, directory, null, "opencode.cmd", out var onPathCommand))
            {
                yield return onPathCommand;
            }

            if (TryAddCandidate(seen, directory, null, "opencode.exe", out var onPathExe))
            {
                yield return onPathExe;
            }
        }
    }

    private static bool TryAddCandidate(
        HashSet<string> seen,
        string? directory,
        string? subdirectory,
        string fileName,
        out string candidate)
    {
        candidate = string.Empty;

        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        string combined;
        try
        {
            combined = string.IsNullOrWhiteSpace(subdirectory)
                ? Path.Combine(directory, fileName)
                : Path.Combine(directory, subdirectory, fileName);
        }
        catch (ArgumentException)
        {
            // Ignore malformed PATH entries and continue searching.
            return false;
        }

        if (!seen.Add(combined))
        {
            return false;
        }

        candidate = combined;
        return true;
    }

    private static bool TryQueryDatabasePath(
        string commandPath,
        out string databasePath,
        out string error)
    {
        databasePath = string.Empty;
        error = string.Empty;

        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            // /s with doubled outer quotes runs a quoted command path correctly
            // even when the path contains spaces.
            Arguments = $"/d /s /c \"\"{commandPath}\" debug paths db\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                error = "could not start the command";
                return false;
            }

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(DiscoveryTimeoutMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                error = "did not report a path within the timeout";
                return false;
            }

            var output = outputTask.GetAwaiter().GetResult().Trim();
            var standardError = errorTask.GetAwaiter().GetResult().Trim();

            if (process.ExitCode != 0)
            {
                error = string.IsNullOrWhiteSpace(standardError)
                    ? $"exit code {process.ExitCode}"
                    : standardError;
                return false;
            }

            var candidate = output
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .LastOrDefault()
                ?.Trim();

            if (string.IsNullOrWhiteSpace(candidate))
            {
                error = "returned an empty database path";
                return false;
            }

            databasePath = Path.GetFullPath(candidate);
            return true;
        }
        catch (Exception ex) when (
            ex is Win32Exception
                or InvalidOperationException
                or NotSupportedException
                or ArgumentException
                or System.Security.SecurityException
                or IOException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string? GetDefaultDatabasePath()
    {
        var userProfile = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(userProfile))
        {
            return null;
        }

        var candidate = Path.Combine(
            userProfile,
            ".local",
            "share",
            "opencode",
            "opencode.db");

        return File.Exists(candidate) ? candidate : null;
    }
}
