namespace opencodesessionlauncher;

internal static class Program
{
    private const string RefreshSnapshotArgument = "--refresh-snapshot";

    [STAThread]
    private static int Main(string[] args)
    {
        var paths = new LauncherPaths();
        var snapshotService = new SessionSnapshotService(paths);

        if (args.Any(argument => string.Equals(
                argument,
                RefreshSnapshotArgument,
                StringComparison.OrdinalIgnoreCase)))
        {
            return RefreshSnapshotWithoutWindow(paths, snapshotService);
        }

        ApplicationConfiguration.Initialize();

        var repository = new SessionSnapshotRepository(paths);
        var sessionLauncher = new OpenCodeSessionLauncher();
        var deleteService = new SessionDeleteService(paths);
        var renameService = new SessionRenameService(paths);
        var stateStore = new LauncherStateStore(paths);

        Application.Run(new SessionLauncherWindow(
            snapshotService,
            repository,
            sessionLauncher,
            deleteService,
            renameService,
            stateStore));

        return 0;
    }

    private static int RefreshSnapshotWithoutWindow(
        LauncherPaths paths,
        SessionSnapshotService snapshotService)
    {
        try
        {
            _ = snapshotService.Refresh();
            return 0;
        }
        catch (Exception error)
        {
            try
            {
                Directory.CreateDirectory(paths.DataDirectory);
                File.WriteAllText(
                    paths.LastRefreshErrorPath,
                    $"{DateTimeOffset.Now:O}{Environment.NewLine}{error}");
            }
            catch
            {
                // Preserve the refresh failure as the process exit code.
            }

            return 1;
        }
    }
}
