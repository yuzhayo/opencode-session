using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace opencodesessionlauncher;

internal sealed class SessionSnapshotService
{
    private static readonly JsonSerializerOptions StatusJsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly LauncherPaths _paths;

    public SessionSnapshotService(LauncherPaths paths)
    {
        _paths = paths;
    }

    public SnapshotRefreshResult Refresh()
    {
        Directory.CreateDirectory(_paths.DataDirectory);

        using var refreshMutex = new Mutex(false, SnapshotMutex.Name);
        var ownsMutex = SnapshotMutex.TryAcquire(refreshMutex, TimeSpan.Zero);
        if (!ownsMutex)
        {
            throw new InvalidOperationException(
                "Another snapshot refresh is already running.");
        }

        try
        {
            return RefreshWhileLocked();
        }
        finally
        {
            refreshMutex.ReleaseMutex();
        }
    }

    private SnapshotRefreshResult RefreshWhileLocked()
    {
        var sourcePath = OpenCodeDatabaseLocator.DiscoverDatabasePath();
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException(
                "OpenCode reported a database path that does not exist.",
                sourcePath);
        }

        var snapshotPath = _paths.SnapshotDatabasePath;
        var nextSnapshotPath = snapshotPath + ".next";
        var previousSnapshotPath = snapshotPath + ".previous";

        DeleteIfPresent(nextSnapshotPath);
        DeleteIfPresent(previousSnapshotPath);

        try
        {
            CreateOnlineBackup(sourcePath, nextSnapshotPath);
            var sessionCount = ValidateSnapshot(nextSnapshotPath);
            ReplaceSnapshot(nextSnapshotPath, snapshotPath, previousSnapshotPath);

            var snapshotFile = new FileInfo(snapshotPath);
            var result = new SnapshotRefreshResult(
                sourcePath,
                snapshotPath,
                DateTimeOffset.Now,
                snapshotFile.Length,
                sessionCount);

            WriteStatus(result);
            DeleteIfPresent(_paths.LastRefreshErrorPath);
            return result;
        }
        catch
        {
            DeleteIfPresent(nextSnapshotPath);
            throw;
        }
        finally
        {
            DeleteIfPresent(previousSnapshotPath);
            DeleteIfPresent(nextSnapshotPath + "-wal");
            DeleteIfPresent(nextSnapshotPath + "-shm");
        }
    }

    private static void CreateOnlineBackup(
        string sourcePath,
        string destinationPath)
    {
        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 60
        }.ToString();

        var destinationConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 60
        }.ToString();

        using var source = new SqliteConnection(sourceConnectionString);
        using var destination = new SqliteConnection(destinationConnectionString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static long ValidateSnapshot(string snapshotPath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = snapshotPath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 60
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using (var integrityCommand = connection.CreateCommand())
        {
            integrityCommand.CommandText = "PRAGMA quick_check;";
            var integrityResult = Convert.ToString(
                integrityCommand.ExecuteScalar());

            if (!string.Equals(
                    integrityResult,
                    "ok",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"The copied database failed validation: {integrityResult}");
            }
        }

        using (var schemaCommand = connection.CreateCommand())
        {
            schemaCommand.CommandText = """
                SELECT COUNT(*)
                FROM sqlite_master
                WHERE type = 'table'
                  AND name IN ('session_v2', 'session_message');
                """;

            if (Convert.ToInt32(schemaCommand.ExecuteScalar()) != 2)
            {
                throw new InvalidDataException(
                    "The copied database does not contain the OpenCode session tables.");
            }
        }

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*) FROM session_v2;";
        return Convert.ToInt64(countCommand.ExecuteScalar());
    }

    private static void ReplaceSnapshot(
        string nextSnapshotPath,
        string snapshotPath,
        string previousSnapshotPath)
    {
        SqliteConnection.ClearAllPools();

        if (File.Exists(snapshotPath))
        {
            File.Replace(
                nextSnapshotPath,
                snapshotPath,
                previousSnapshotPath,
                ignoreMetadataErrors: true);
            return;
        }

        File.Move(nextSnapshotPath, snapshotPath);
    }

    private void WriteStatus(SnapshotRefreshResult result)
    {
        var nextStatusPath = _paths.SnapshotStatusPath + ".next";
        var json = JsonSerializer.Serialize(result, StatusJsonOptions);
        File.WriteAllText(nextStatusPath, json);
        File.Move(nextStatusPath, _paths.SnapshotStatusPath, overwrite: true);
    }

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
