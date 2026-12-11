using Microsoft.Data.Sqlite;

namespace opencodesessionlauncher;

internal sealed class SessionRenameService
{
    public void Rename(
        string databasePath,
        string sessionId,
        string title,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException(
                "A session title cannot be empty.",
                nameof(title));
        }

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
            command.Parameters.AddWithValue("$title", title.Trim());
            command.Parameters.AddWithValue("$id", sessionId);

            if (command.ExecuteNonQuery() == 0)
            {
                throw new InvalidOperationException("That session no longer exists in the OpenCode database.");
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
