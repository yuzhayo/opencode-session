using System.Runtime.InteropServices;

namespace opencodesessionlauncher;

/// <summary>
/// Applies the Windows dark theme to native scrollbars. WinForms exposes no
/// managed property for scrollbar colour, so the OS theme call is the only
/// option; auto-hide is not offered by this API.
/// </summary>
internal static class WindowsDarkScrollBar
{
    private const string DarkModeTheme = "DarkMode_Explorer";
    private const int ForceDarkAppMode = 2;

    private static bool _processModeRequested;

    /// <summary>
    /// Requests process-wide dark app mode so native scrollbars render dark.
    /// Safe to call more than once and ignored on unsupported Windows versions.
    /// </summary>
    public static void EnableProcessDarkMode()
    {
        if (_processModeRequested
            || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        _processModeRequested = true;

        try
        {
            _ = SetPreferredAppMode(ForceDarkAppMode);
            FlushMenuThemes();
        }
        catch (DllNotFoundException)
        {
            // uxtheme is unavailable; per-control theming still applies.
        }
        catch (EntryPointNotFoundException)
        {
            // The undocumented ordinals are absent on this build; fall back to
            // the documented per-control theme call only.
        }
    }

    /// <summary>Applies the dark scrollbar theme to one control window.</summary>
    public static void Apply(nint windowHandle)
    {
        if (windowHandle == nint.Zero
            || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        _ = SetWindowTheme(windowHandle, DarkModeTheme, null);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetWindowTheme(
        nint windowHandle,
        string subAppName,
        string? subIdList);

    [DllImport("uxtheme.dll", EntryPoint = "#135", ExactSpelling = true)]
    private static extern int SetPreferredAppMode(int appMode);

    [DllImport("uxtheme.dll", EntryPoint = "#136", ExactSpelling = true)]
    private static extern void FlushMenuThemes();
}
