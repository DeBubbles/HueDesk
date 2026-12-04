using Microsoft.Win32;

namespace HueDesk.Services;

/// <summary>
/// Starten met Windows via HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// HueDesk start dan met "--tray": enkel het icoon naast de klok, zonder venster.
/// </summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HueDesk";

    private static string Command => $"\"{Environment.ProcessPath}\" --tray";

    public static bool IsEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value && value.Length > 0;
        }
    }

    public static void Set(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>Werkt het pad bij als de exe verplaatst werd (bv. na een nieuwe build in een andere map).</summary>
    public static void RefreshPath()
    {
        if (IsEnabled) Set(true);
    }
}
