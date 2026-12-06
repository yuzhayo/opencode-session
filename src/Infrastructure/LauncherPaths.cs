namespace opencodesessionlauncher;

internal sealed class LauncherPaths
{
    private const string DataDirectoryEnvironmentVariable = "OPENCODE_SESSION_LAUNCHER_DATA";

    public LauncherPaths()
    {
        WorkspaceRoot = FindWorkspaceRoot();

        var configuredDataDirectory = Environment.GetEnvironmentVariable(
            DataDirectoryEnvironmentVariable);

        DataDirectory = string.IsNullOrWhiteSpace(configuredDataDirectory)
            ? Path.Combine(WorkspaceRoot, "data")
            : Path.GetFullPath(configuredDataDirectory);
    }

    public string WorkspaceRoot { get; }

    public string DataDirectory { get; }

    public string SnapshotDatabasePath => Path.Combine(
        DataDirectory,
        "opencode-snapshot.db");

    public string SnapshotStatusPath => Path.Combine(
        DataDirectory,
        "snapshot-status.json");

    public string LastRefreshErrorPath => Path.Combine(
        DataDirectory,
        "last-refresh-error.txt");

    public string LauncherStatePath => Path.Combine(
        DataDirectory,
        "launcher-state.json");

    private static string FindWorkspaceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(
                    directory.FullName,
                    "opencode-session-launcher.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return AppContext.BaseDirectory;
    }
}
