namespace opencodesessionlauncher;

internal sealed class LauncherState
{
    public Dictionary<string, int> ColumnWidths { get; set; } =
        new(StringComparer.Ordinal);

    public Dictionary<string, float> FillWeights { get; set; } =
        new(StringComparer.Ordinal);

    public string? SortColumn { get; set; }

    public bool SortDescending { get; set; }

    // Window frame and splitter, so the launcher reopens exactly as it was left.
    public bool WindowMaximized { get; set; }

    public int? WindowLeft { get; set; }

    public int? WindowTop { get; set; }

    public int? WindowWidth { get; set; }

    public int? WindowHeight { get; set; }

    public int? SplitterDistance { get; set; }
}
