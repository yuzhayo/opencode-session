namespace opencodesessionlauncher;

internal enum ConversationEntryKind
{
    User,
    Assistant,
    Reasoning,
    Tool,
    System
}

internal sealed record ConversationEntry(
    ConversationEntryKind Kind,
    string Text,
    DateTimeOffset CreatedAt);
