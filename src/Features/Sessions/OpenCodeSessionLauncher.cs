using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace opencodesessionlauncher;

internal sealed class OpenCodeSessionLauncher
{
    private static readonly Regex SessionIdPattern = new(
        @"\Ases[A-Za-z0-9._-]+\z",
        RegexOptions.CultureInvariant);

    public void OpenCli(SessionSummary session, string? cliPath)
    {
        ArgumentNullException.ThrowIfNull(session);
        ValidateSessionId(session.Id);

        if (!Directory.Exists(session.Directory))
        {
            throw new DirectoryNotFoundException(
                $"The session directory no longer exists: {session.Directory}");
        }

        // A different CLI version can replace the shared service when it connects.
        cliPath = OpenCodeCliLocator.FindRunningDesktopCli() ?? cliPath;
        if (!File.Exists(cliPath))
        {
            cliPath = OpenCodeCliLocator.FindInstalledCommands().FirstOrDefault()
                ?? throw new FileNotFoundException("The OpenCode CLI was not found on PATH or in its known install locations.");
        }

        var powerShellPath = FindPowerShell();
        var openSessionCommand = BuildOpenSessionCommand(session, cliPath);
        var windowsTerminalPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft",
            "WindowsApps",
            "wt.exe");

        if (File.Exists(windowsTerminalPath))
        {
            StartInWindowsTerminal(
                windowsTerminalPath,
                powerShellPath,
                openSessionCommand,
                session.Directory);
            return;
        }

        StartInPowerShell(
            powerShellPath,
            openSessionCommand,
            session.Directory);
    }

    public void OpenDesktop(SessionSummary session)
    {
        ArgumentNullException.ThrowIfNull(session);
        ValidateSessionId(session.Id);

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = $"opencode://session/{session.Id}",
                UseShellExecute = true
            });
        }
        catch (Win32Exception error)
        {
            throw new InvalidOperationException(
                $"Windows could not open the session link. Check that OpenCode Desktop is installed and registered for opencode: links.\n\n{error.Message}",
                error);
        }
    }

    private static void ValidateSessionId(string sessionId)
    {
        if (sessionId.Length > 256
            || sessionId.Contains("..", StringComparison.Ordinal)
            || !SessionIdPattern.IsMatch(sessionId))
        {
            throw new InvalidDataException("The selected session has an invalid OpenCode session ID.");
        }
    }

    private static void StartInWindowsTerminal(
        string windowsTerminalPath,
        string powerShellPath,
        string openSessionCommand,
        string workingDirectory)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = windowsTerminalPath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false
        };

        startInfo.ArgumentList.Add("-d");
        startInfo.ArgumentList.Add(workingDirectory);
        AddPowerShellArguments(
            startInfo,
            powerShellPath,
            openSessionCommand,
            includeExecutable: true);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "Windows Terminal could not be started.");
    }

    private static void StartInPowerShell(
        string powerShellPath,
        string openSessionCommand,
        string workingDirectory)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = powerShellPath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = true
        };
        AddPowerShellArguments(
            startInfo,
            powerShellPath,
            openSessionCommand,
            includeExecutable: false);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException(
                "PowerShell could not be started.");
    }

    private static void AddPowerShellArguments(
        ProcessStartInfo startInfo,
        string powerShellPath,
        string openSessionCommand,
        bool includeExecutable)
    {
        if (includeExecutable)
        {
            startInfo.ArgumentList.Add(powerShellPath);
        }

        startInfo.ArgumentList.Add("-NoLogo");
        startInfo.ArgumentList.Add("-NoExit");
        startInfo.ArgumentList.Add("-EncodedCommand");
        startInfo.ArgumentList.Add(EncodePowerShellCommand(openSessionCommand));
    }

    private static string EncodePowerShellCommand(string command)
    {
        return Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
    }

    private static string BuildOpenSessionCommand(SessionSummary session, string cliPath)
    {
        var escapedDirectory = session.Directory.Replace("'", "''");
        var escapedCliPath = cliPath.Replace("'", "''");
        return $"Set-Location -LiteralPath '{escapedDirectory}' -ErrorAction Stop; "
            + $"& '{escapedCliPath}' --session '{session.Id}'";
    }

    private static string FindPowerShell()
    {
        var powerShell7Path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "PowerShell",
            "7",
            "pwsh.exe");

        if (File.Exists(powerShell7Path))
        {
            return powerShell7Path;
        }

        var powerShell7OnPath = FindOnPath("pwsh.exe");
        if (powerShell7OnPath is not null)
        {
            return powerShell7OnPath;
        }

        var windowsPowerShellPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "System32",
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");

        if (File.Exists(windowsPowerShellPath))
        {
            return windowsPowerShellPath;
        }

        throw new FileNotFoundException(
            "PowerShell 7 or Windows PowerShell could not be found.");
    }

    private static string? FindOnPath(string executableName)
    {
        var pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            return null;
        }

        foreach (var directory in pathValue.Split(
                     Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries
                     | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(directory, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                // Ignore malformed PATH entries and continue searching.
            }
        }

        return null;
    }
}
