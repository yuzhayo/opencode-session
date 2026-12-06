using System.Text.Json;

namespace opencodesessionlauncher;

internal sealed class LauncherStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly LauncherPaths _paths;

    public LauncherStateStore(LauncherPaths paths)
    {
        _paths = paths;
    }

    public LauncherState Load()
    {
        try
        {
            if (!File.Exists(_paths.LauncherStatePath))
            {
                return new LauncherState();
            }

            var json = File.ReadAllText(_paths.LauncherStatePath);
            var state = JsonSerializer.Deserialize<LauncherState>(json, JsonOptions)
                ?? new LauncherState();

            // Hand-edited or older files can carry null collections.
            state.ColumnWidths ??= new Dictionary<string, int>(StringComparer.Ordinal);
            state.FillWeights ??= new Dictionary<string, float>(StringComparer.Ordinal);
            return state;
        }
        catch (Exception)
        {
            // A missing or malformed preferences file must never block startup.
            return new LauncherState();
        }
    }

    public void Save(LauncherState state)
    {
        try
        {
            Directory.CreateDirectory(_paths.DataDirectory);

            var nextPath = _paths.LauncherStatePath + ".next";
            var json = JsonSerializer.Serialize(state, JsonOptions);
            File.WriteAllText(nextPath, json);
            File.Move(nextPath, _paths.LauncherStatePath, overwrite: true);
        }
        catch (Exception)
        {
            // Losing window layout preferences must never block or crash close.
        }
    }
}
