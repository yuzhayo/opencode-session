using System.Runtime.InteropServices;

namespace opencodesessionlauncher;

internal static class WindowsDarkTitleBar
{
    private const int UseImmersiveDarkMode = 20;

    public static void Apply(nint windowHandle)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        var enabled = 1;
        _ = DwmSetWindowAttribute(
            windowHandle,
            UseImmersiveDarkMode,
            ref enabled,
            sizeof(int));
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(
        nint windowHandle,
        int attribute,
        ref int attributeValue,
        int attributeSize);
}
