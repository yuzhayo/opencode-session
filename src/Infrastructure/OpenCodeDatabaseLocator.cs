using System.ComponentModel;
using System.Diagnostics;

namespace opencodesessionlauncher;

internal sealed record OpenCodeDatabaseLocation(string DatabasePath, string? CliPath);

internal static class OpenCodeDatabaseLocator
{
    private const int DiscoveryTimeoutMilliseconds = 30_000;

    public static string DiscoverDatabasePath() => DiscoverDatabase().DatabasePath;

    public static OpenCodeDatabaseLocation DiscoverDatabase()
    {
        var configuredPath = Environment.GetEnvironmentVariable("OPENCODE_DB");
        if (configuredPath == ":memory:")
        {
            throw new InvalidOperationException("OpenCode is configured to use an in-memory database.");
        }

        if (!string.IsNullOrWhiteSpace(configuredPath) && Path.IsPathFullyQualified(configuredPath))
        {
            return new OpenCodeDatabaseLocation(RequireExistingDatabase(configuredPath), null);
        }

        var attempts = new List<string>();

        foreach (var commandPath in OpenCodeCliLocator.FindInstalledCommands())
        {
            if (TryQueryDatabasePath(commandPath, out var databasePath, out var error))
            {
                return new OpenCodeDatabaseLocation(RequireExistingDatabase(databasePath), commandPath);
            }

            attempts.Add(string.IsNullOrWhiteSpace(error)
                ? commandPath
                : $"{commandPath} ({error})");
        }

        if (string.IsNullOrWhiteSpace(configuredPath) && GetDefaultDatabasePath() is { } defaultPath)
        {
            return new OpenCodeDatabaseLocation(defaultPath, null);
        }

        var detail = attempts.Count == 0
            ? "no OpenCode command was found on PATH or in the known install locations"
            : string.Join("; ", attempts);

        throw new InvalidOperationException(
            $"OpenCode could not report its database path. Tried: {detail}");
    }

    private static string RequireExistingDatabase(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
        {
            throw new FileNotFoundException($"The live OpenCode database could not be found: {path}", path);
        }

        return Path.GetFullPath(path);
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
            FileName = commandPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        if (string.Equals(Path.GetExtension(commandPath), ".cmd", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            startInfo.Environment["OPENCODE_SESSION_LAUNCHER_CLI"] = commandPath;
            startInfo.Arguments = "/d /s /v:off /c \"\"%OPENCODE_SESSION_LAUNCHER_CLI%\" debug paths db\"";
        }
        else
        {
            startInfo.ArgumentList.Add("debug");
            startInfo.ArgumentList.Add("paths");
            startInfo.ArgumentList.Add("db");
        }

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

            databasePath = candidate;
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
        var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (string.IsNullOrWhiteSpace(dataHome))
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrWhiteSpace(userProfile))
            {
                return null;
            }

            dataHome = Path.Combine(userProfile, ".local", "share");
        }

        var candidate = Path.Combine(dataHome, "opencode", "opencode.db");
        return Path.IsPathFullyQualified(candidate) && File.Exists(candidate) ? candidate : null;
    }
}
