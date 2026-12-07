using Microsoft.Data.Sqlite;

namespace opencodesessionlauncher;

internal sealed record SessionRenameResult(bool SnapshotUpdated);

internal sealed class SessionRenameService
{
    private readonly LauncherPaths _paths;

    public SessionRenameService(LauncherPaths paths)
    {
        _paths = paths;
    }

    public SessionRenameResult Rename(
        string sessionId,
        string title,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        var normalizedTitle = NormalizeTitle(title);

        // The snapshot file can be swapped by a refresh, so a rename serializes
        // against refreshes and deletes through the same mutex.
        using var mutex = new Mutex(false, SnapshotMutex.Name);
        if (!SnapshotMutex.TryAcquire(mutex, TimeSpan.FromSeconds(10)))
        {
            throw new InvalidOperationException(
                "Another snapshot refresh is already running. Try again when it finishes.");
        }

        try
        {
            var livePath = OpenCodeDatabaseLocator.DiscoverDatabasePath();
            if (!File.Exists(livePath))
            {
                throw new FileNotFoundException(
                    "OpenCode reported a database path that does not exist.",
                    livePath);
            }

            var liveUpdates = RenameInDatabase(
                livePath,
                sessionId,
                normalizedTitle,
                cancellationToken);
            if (liveUpdates == 0)
            {
                throw new InvalidOperationException(
                    "That session no longer exists in the OpenCode database.");
            }

            var snapshotUpdated = false;
            if (File.Exists(_paths.SnapshotDatabasePath))
            {
                try
                {
                    RenameInDatabase(
                        _paths.SnapshotDatabasePath,
                        sessionId,
                        normalizedTitle,
                        cancellationToken);
                    snapshotUpdated = true;
                }
                catch (Exception)
                {
                    // The live rename already succeeded. Report the stale copy
                    // through the result instead of failing the whole action.
                }
            }

            return new SessionRenameResult(snapshotUpdated);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static string NormalizeTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException(
                "A session title cannot be empty.",
                nameof(title));
        }

        return title.Trim();
    }

    private static int RenameInDatabase(
        string databasePath,
        string sessionId,
        string title,
        CancellationToken cancellationToken)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 60
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var transaction = connection.BeginTransaction();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE session_v2
                SET title = $title
                WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$id", sessionId);

            var affected = command.ExecuteNonQuery();
            transaction.Commit();
            return affected;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
