namespace opencodesessionlauncher;

internal sealed record SnapshotRefreshResult(
    string SourceDatabasePath,
    string SnapshotDatabasePath,
    DateTimeOffset RefreshedAt,
    long Bytes,
    long SessionCount);
