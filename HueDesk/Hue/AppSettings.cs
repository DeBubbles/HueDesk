using System.IO;
using System.Text.Json;

namespace HueDesk.Hue;

/// <summary>Instellingen van HueDesk zelf, in %APPDATA%\HueDesk\settings.json.</summary>
public class AppSettings
{
    /// <summary>Venster sluiten = verbergen naar het systeemvak (naast de klok).</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>De melding "HueDesk draait verder naast de klok" is al eens getoond.</summary>
    public bool TrayHintShown { get; set; }

    /// <summary>"Niet meer vragen" aangevinkt bij de vraag om te installeren.</summary>
    public bool InstallDontAsk { get; set; }

    /// <summary>Taal van de interface: en, nl, fr of de. Standaard Engels.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Sneltoets voor het snelpaneel, bv. "Ctrl+Alt+H". Leeg = uit.</summary>
    public string QuickPanelHotKey { get; set; } = "Ctrl+Alt+H";

    /// <summary>Sneltoets om alle lampen uit te zetten. Leeg = uit.</summary>
    public string AllOffHotKey { get; set; } = "Ctrl+Alt+U";

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HueDesk", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // Kapot bestand: standaardinstellingen gebruiken.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Niet kunnen opslaan is geen reden om de app te laten crashen.
        }
    }
}
