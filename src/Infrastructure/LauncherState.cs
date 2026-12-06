namespace opencodesessionlauncher;

internal sealed class LauncherState
{
    public Dictionary<string, int> ColumnWidths { get; set; } =
        new(StringComparer.Ordinal);

    public Dictionary<string, float> FillWeights { get; set; } =
        new(StringComparer.Ordinal);

    public string? SortColumn { get; set; }

    public bool SortDescending { get; set; }
}
