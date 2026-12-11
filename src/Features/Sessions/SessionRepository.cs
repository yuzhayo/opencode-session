using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace opencodesessionlauncher;

internal sealed class SessionRepository
{
    private const int MaximumTechnicalDetailLength = 2_000;
    private const int MaximumReasoningLength = 4_000;

    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true
    };

    public (OpenCodeDatabaseLocation Database, IReadOnlyList<SessionSummary> Sessions) LoadSessions()
    {
        var database = OpenCodeDatabaseLocator.DiscoverDatabase();
        return (database, GetSessions(database.DatabasePath));
    }

    private static IReadOnlyList<SessionSummary> GetSessions(string databasePath)
    {
        using var connection = CreateReadOnlyConnection(databasePath);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                id,
                COALESCE(NULLIF(title, ''), NULLIF(slug, ''), id),
                directory,
                time_updated,
                time_archived,
                parent_id,
                (
                    SELECT MAX(time_created)
                    FROM session_message
                    WHERE session_id = session_v2.id
                ) AS last_log_at
            FROM session_v2
            ORDER BY time_updated DESC, id DESC;
            """;

        using var reader = command.ExecuteReader();
        var sessions = new List<SessionSummary>();

        while (reader.Read())
        {
            sessions.Add(new SessionSummary(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                FromUnixMilliseconds(reader.GetInt64(3)),
                !reader.IsDBNull(4),
                !reader.IsDBNull(5),
                reader.IsDBNull(6) ? null : FromUnixMilliseconds(reader.GetInt64(6))));
        }

        return sessions;
    }

    public IReadOnlyList<ConversationEntry> GetConversation(
        string databasePath,
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);

        using var connection = CreateReadOnlyConnection(databasePath);
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: true);

        // Read both layouts from the same database state while OpenCode writes new entries.
        var partsByMessage = ReadMessageParts(connection, transaction, sessionId, cancellationToken);

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, type, data, time_created
            FROM session_message
            WHERE session_id = $session_id
            ORDER BY seq ASC;
            """;
        command.Parameters.AddWithValue("$session_id", sessionId);

        using var reader = command.ExecuteReader();
        var entries = new List<ConversationEntry>();

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var messageId = reader.GetString(0);
            var messageType = reader.GetString(1);
            var data = reader.GetString(2);
            var createdAt = FromUnixMilliseconds(reader.GetInt64(3));

            partsByMessage.TryGetValue(messageId, out var parts);
            ParseMessage(entries, messageType, data, createdAt, parts);
        }

        return entries;
    }

    public long CountMessages(string databasePath, IReadOnlyList<string> sessionIds)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);
        if (sessionIds.Count == 0)
        {
            return 0;
        }

        using var connection = CreateReadOnlyConnection(databasePath);
        connection.Open();

        var idClauses = new List<string>(sessionIds.Count);
        using var command = connection.CreateCommand();
        for (var i = 0; i < sessionIds.Count; i++)
        {
            var parameterName = $"$id{i}";
            idClauses.Add(parameterName);
            command.Parameters.AddWithValue(parameterName, sessionIds[i]);
        }

        command.CommandText = $"""
            SELECT COUNT(*)
            FROM session_message
            WHERE session_id IN ({string.Join(", ", idClauses)});
            """;

        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void EnsureSessionExists(string databasePath, string sessionId)
    {
        using var connection = CreateReadOnlyConnection(databasePath);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM session_v2 WHERE id = $id;";
        command.Parameters.AddWithValue("$id", sessionId);
        if (command.ExecuteScalar() is null)
        {
            throw new InvalidOperationException("That session no longer exists in OpenCode. Click Reload to update the list.");
        }
    }

    private static SqliteConnection CreateReadOnlyConnection(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString();

        return new SqliteConnection(connectionString);
    }

    private static Dictionary<string, List<string>> ReadMessageParts(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sessionId,
        CancellationToken cancellationToken)
    {
        var partsByMessage = new Dictionary<string, List<string>>(
            StringComparer.Ordinal);

        if (!TableExists(connection, transaction, "session_part"))
        {
            return partsByMessage;
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT message_id, data
            FROM session_part
            WHERE session_id = $session_id
            ORDER BY message_id ASC, ordinal ASC;
            """;
        command.Parameters.AddWithValue("$session_id", sessionId);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var messageId = reader.GetString(0);
            if (!partsByMessage.TryGetValue(messageId, out var parts))
            {
                parts = [];
                partsByMessage.Add(messageId, parts);
            }

            parts.Add(reader.GetString(1));
        }

        return partsByMessage;
    }

    private static bool TableExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1
            FROM sqlite_master
            WHERE type = 'table' AND name = $name
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$name", tableName);

        return command.ExecuteScalar() is not null;
    }

    private static void ParseMessage(
        ICollection<ConversationEntry> entries,
        string messageType,
        string data,
        DateTimeOffset createdAt,
        IReadOnlyList<string>? parts)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;

            switch (messageType)
            {
                case "user":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.User,
                        GetString(root, "text"),
                        createdAt);
                    break;

                case "assistant":
                    ParseAssistant(entries, root, createdAt, parts);
                    break;

                case "system":
                case "synthetic":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.System,
                        GetString(root, "text"),
                        createdAt);
                    break;

                case "compaction":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.System,
                        BuildCompactionText(root),
                        createdAt);
                    break;

                case "agent-switched":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.System,
                        $"Agent switched to {GetString(root, "agent") ?? "unknown"}.",
                        createdAt);
                    break;

                case "model-switched":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.System,
                        $"Model switched to {DescribeJsonProperty(root, "model")}.",
                        createdAt);
                    break;

                case "location-switched":
                    AddTextEntry(
                        entries,
                        ConversationEntryKind.System,
                        $"Location switched to {DescribeJsonProperty(root, "location")}.",
                        createdAt);
                    break;

                case "idle":
                    var outcome = GetString(root, "outcome");
                    if (!string.IsNullOrWhiteSpace(outcome))
                    {
                        AddTextEntry(
                            entries,
                            ConversationEntryKind.System,
                            $"Session became idle: {outcome}.",
                            createdAt);
                    }
                    break;
            }
        }
        catch (JsonException error)
        {
            AddTextEntry(
                entries,
                ConversationEntryKind.System,
                $"Could not decode a {messageType} message: {error.Message}",
                createdAt);
        }
    }

    private static void ParseAssistant(
        ICollection<ConversationEntry> entries,
        JsonElement root,
        DateTimeOffset createdAt,
        IReadOnlyList<string>? parts)
    {
        if (root.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.Array
            && content.GetArrayLength() > 0)
        {
            foreach (var item in content.EnumerateArray())
            {
                AddAssistantItem(entries, item, createdAt);
            }

            return;
        }

        if (parts is null)
        {
            return;
        }

        foreach (var part in parts)
        {
            try
            {
                using var document = JsonDocument.Parse(part);
                AddAssistantItem(entries, document.RootElement, createdAt);
            }
            catch (JsonException error)
            {
                AddTextEntry(
                    entries,
                    ConversationEntryKind.System,
                    $"Could not decode a conversation part: {error.Message}",
                    createdAt);
            }
        }
    }

    private static void AddAssistantItem(
        ICollection<ConversationEntry> entries,
        JsonElement item,
        DateTimeOffset createdAt)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        switch (GetString(item, "type"))
        {
            case "text":
                AddTextEntry(
                    entries,
                    ConversationEntryKind.Assistant,
                    GetString(item, "text"),
                    createdAt);
                break;

            case "reasoning":
                AddTextEntry(
                    entries,
                    ConversationEntryKind.Reasoning,
                    LimitText(
                        GetString(item, "text"),
                        MaximumReasoningLength,
                        "reasoning"),
                    createdAt);
                break;

            case "tool":
                AddTextEntry(
                    entries,
                    ConversationEntryKind.Tool,
                    BuildToolText(item),
                    createdAt);
                break;
        }
    }

    private static string BuildToolText(JsonElement tool)
    {
        var name = GetString(tool, "name") ?? "tool";
        if (!tool.TryGetProperty("state", out var state)
            || state.ValueKind != JsonValueKind.Object)
        {
            return name;
        }

        var status = GetString(state, "status") ?? "unknown";
        var text = new StringBuilder($"{name} [{status}]");

        if (state.TryGetProperty("input", out var input)
            && input.ValueKind is not JsonValueKind.Null
            && input.ValueKind is not JsonValueKind.Undefined)
        {
            text.AppendLine();
            text.AppendLine("Input:");
            text.Append(LimitTechnicalDetail(PrettyPrint(input)));
        }

        if (state.TryGetProperty("error", out var error)
            && error.ValueKind is not JsonValueKind.Null
            && error.ValueKind is not JsonValueKind.Undefined)
        {
            text.AppendLine();
            text.AppendLine("Error:");
            text.Append(LimitTechnicalDetail(PrettyPrint(error)));
        }

        if (state.TryGetProperty("content", out var output)
            && output.ValueKind == JsonValueKind.Array)
        {
            var outputCount = output.GetArrayLength();
            if (outputCount > 0)
            {
                text.AppendLine();
                text.Append($"Saved tool output ({outputCount:N0} item(s)).");
            }
        }

        return text.ToString();
    }

    private static string BuildCompactionText(JsonElement root)
    {
        var summary = GetString(root, "summary");
        var reason = GetString(root, "reason");

        if (string.IsNullOrWhiteSpace(summary))
        {
            return string.IsNullOrWhiteSpace(reason)
                ? "Conversation compacted."
                : $"Conversation compacted: {reason}.";
        }

        return string.IsNullOrWhiteSpace(reason)
            ? $"Conversation compacted.\n\n{summary}"
            : $"Conversation compacted: {reason}.\n\n{summary}";
    }

    private static string DescribeJsonProperty(
        JsonElement root,
        string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return "unknown";
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? "unknown";
        }

        return PrettyPrint(value).ReplaceLineEndings(" ");
    }

    private static string PrettyPrint(JsonElement value)
    {
        return JsonSerializer.Serialize(value, PrettyJsonOptions);
    }

    private static string LimitTechnicalDetail(string value)
    {
        if (value.Length <= MaximumTechnicalDetailLength)
        {
            return value;
        }

        return string.Concat(
            value.AsSpan(0, MaximumTechnicalDetailLength),
            "\n[… technical detail truncated …]");
    }

    private static string? LimitText(
        string? value,
        int maximumLength,
        string label)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Length <= maximumLength)
        {
            return value;
        }

        return string.Concat(
            value.AsSpan(0, maximumLength),
            $"\n[… {label} truncated …]");
    }

    private static void AddTextEntry(
        ICollection<ConversationEntry> entries,
        ConversationEntryKind kind,
        string? text,
        DateTimeOffset createdAt)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            entries.Add(new ConversationEntry(kind, text.Trim(), createdAt));
        }
    }

    private static string? GetString(
        JsonElement root,
        string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static DateTimeOffset FromUnixMilliseconds(long value)
    {
        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(value).ToLocalTime();
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateTimeOffset.MinValue;
        }
    }
}
