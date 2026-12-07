namespace opencodesessionlauncher;

internal sealed record SessionSummary(
    string Id,
    string Title,
    string Directory,
    DateTimeOffset UpdatedAt,
    bool IsArchived,
    bool IsChildSession,
    DateTimeOffset? LastLogAt);
