using Microsoft.Data.Sqlite;

namespace opencodesessionlauncher;

internal sealed class SessionDeleteResult
{
    public SessionDeleteResult(int sessionsRemoved, long messagesRemoved)
    {
        SessionsRemoved = sessionsRemoved;
        MessagesRemoved = messagesRemoved;
    }

    public int SessionsRemoved { get; }

    public long MessagesRemoved { get; }
}

internal sealed class SessionDeleteService
{
    public SessionDeleteResult Delete(
        string databasePath,
        IReadOnlyList<string> sessionIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);
        if (sessionIds.Count == 0)
        {
            throw new ArgumentException(
                "At least one session ID is required.",
                nameof(sessionIds));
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

            var inClause = BuildInClause(sessionIds, out var idParameters);

            long messagesRemoved;
            using (var messageCommand = connection.CreateCommand())
            {
                messageCommand.Transaction = transaction;
                messageCommand.CommandText = $"""
                    DELETE FROM session_message
                    WHERE session_id IN ({inClause});
                    """;
                AddParameters(messageCommand, idParameters);
                messagesRemoved = messageCommand.ExecuteNonQuery();
            }

            int sessionsRemoved;
            using (var sessionCommand = connection.CreateCommand())
            {
                sessionCommand.Transaction = transaction;
                sessionCommand.CommandText = $"""
                    DELETE FROM session_v2
                    WHERE id IN ({inClause});
                    """;
                AddParameters(sessionCommand, idParameters);
                sessionsRemoved = sessionCommand.ExecuteNonQuery();
            }

            transaction.Commit();

            return new SessionDeleteResult(sessionsRemoved, messagesRemoved);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static string BuildInClause(
        IReadOnlyList<string> sessionIds,
        out List<KeyValuePair<string, object>> idParameters)
    {
        var clauses = new List<string>(sessionIds.Count);
        idParameters = new List<KeyValuePair<string, object>>(sessionIds.Count);

        for (var i = 0; i < sessionIds.Count; i++)
        {
            var parameterName = $"@id{i}";
            clauses.Add(parameterName);
            idParameters.Add(new KeyValuePair<string, object>(
                parameterName,
                sessionIds[i]));
        }

        return string.Join(", ", clauses);
    }

    private static void AddParameters(
        SqliteCommand command,
        List<KeyValuePair<string, object>> idParameters)
    {
        foreach (var (name, value) in idParameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
    }
}
