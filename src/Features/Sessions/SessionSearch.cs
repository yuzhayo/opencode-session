namespace opencodesessionlauncher;

internal static class SessionSearch
{
    public static bool Matches(
        SessionSummary session,
        string searchText)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        return session.Title.Contains(
                searchText,
                StringComparison.OrdinalIgnoreCase)
            || session.Id.Contains(
                searchText,
                StringComparison.OrdinalIgnoreCase)
            || session.Directory.Contains(
                searchText,
                StringComparison.OrdinalIgnoreCase);
    }
}
