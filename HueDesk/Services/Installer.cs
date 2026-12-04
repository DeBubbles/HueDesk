using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace HueDesk.Services;

/// <summary>
/// HueDesk installeert zichzelf: de exe gaat naar %LOCALAPPDATA%\Programs\HueDesk, met een snelkoppeling
/// in het Startmenu (en optioneel op het bureaublad) en een vermelding in Windows-instellingen → Apps.
/// Alles per gebruiker, dus zonder administratorrechten.
/// </summary>
public static class Installer
{
    private const string AppName = "HueDesk";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HueDesk";

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    public static string InstalledExe => Path.Combine(InstallDir, "HueDesk.exe");
    private static string CurrentExe => Environment.ProcessPath ?? "";

    private static string StartMenuShortcut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    private static string DesktopShortcut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");

    /// <summary>Deze exe draait vanuit de installatiemap.</summary>
    public static bool IsRunningInstalled =>
        string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

    /// <summary>Er staat al een geïnstalleerde HueDesk (eventueel een oudere versie).</summary>
    public static bool IsInstalled => File.Exists(InstalledExe);

    /// <summary>
    /// Gestart vanuit Visual Studio (bin\Debug of bin\Release). Die build bestaat uit meerdere bestanden
    /// en kan dus niet als losse exe geïnstalleerd worden.
    /// </summary>
    public static bool IsDevBuild =>
        CurrentExe.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase)
        || CurrentExe.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase);

    public static bool CanInstall => !IsRunningInstalled && !IsDevBuild;

    public static string? InstalledVersion
    {
        get
        {
            try { return IsInstalled ? FileVersionInfo.GetVersionInfo(InstalledExe).ProductVersion?.Split('+')[0] : null; }
            catch { return null; }
        }
    }

    public static string CurrentVersion =>
        typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>Kopieert deze exe naar de installatiemap en maakt de snelkoppelingen.</summary>
    public static void Install(bool desktopShortcut)
    {
        Directory.CreateDirectory(InstallDir);

        // Een HueDesk die net afgesloten werd, kan het bestand nog heel even vasthouden.
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Copy(CurrentExe, InstalledExe, overwrite: true);
                break;
            }
            catch (IOException) when (attempt < 10)
            {
                Thread.Sleep(300);
            }
        }

        CreateShortcut(StartMenuShortcut, InstalledExe);
        if (desktopShortcut) CreateShortcut(DesktopShortcut, InstalledExe);
        RegisterUninstall();
    }

    /// <summary>Start de geïnstalleerde exe (na installeren of bijwerken).</summary>
    public static void StartInstalled() =>
        Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallDir });

    // ===== Bureaublad-snelkoppeling (ook vanuit Instellingen) =====

    public static bool HasDesktopShortcut => File.Exists(DesktopShortcut);

    public static void SetDesktopShortcut(bool enabled)
    {
        if (enabled) CreateShortcut(DesktopShortcut, IsInstalled ? InstalledExe : CurrentExe);
        else if (File.Exists(DesktopShortcut)) File.Delete(DesktopShortcut);
    }

    // ===== Verwijderen (via Windows-instellingen → Apps, die "HueDesk.exe --uninstall" start) =====

    public static void Uninstall()
    {
        try { Autostart.Set(false); } catch { }
        foreach (string link in new[] { StartMenuShortcut, DesktopShortcut })
            try { if (File.Exists(link)) File.Delete(link); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false); } catch { }

        // Instellingen en de koppeling met de bridge.
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);
        try { if (Directory.Exists(data)) Directory.Delete(data, recursive: true); } catch { }

        // Een draaiende exe kan zichzelf niet wissen: dat doet een verborgen opdrachtprompt, even na het afsluiten.
        if (Directory.Exists(InstallDir))
        {
            Process.Start(new ProcessStartInfo("cmd.exe",
                $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{InstallDir}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
    }

    private static void RegisterUninstall()
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", CurrentVersion);
        key.SetValue("DisplayIcon", InstalledExe);
        key.SetValue("Publisher", AppName);
        key.SetValue("InstallLocation", InstallDir);
        key.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        try
        {
            key.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        }
        catch { /* niet belangrijk */ }
    }

    /// <summary>Maakt een .lnk via de Windows Script Host (zit standaard in Windows).</summary>
    private static void CreateShortcut(string linkPath, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);
        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
                         ?? throw new InvalidOperationException("WScript.Shell is not available.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic link = shell.CreateShortcut(linkPath);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = target + ",0";
            link.Description = "Philips Hue for Windows";
            link.Save();
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }
}
