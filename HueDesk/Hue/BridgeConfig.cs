using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HueDesk.Hue;

/// <summary>
/// IP-adres en API-sleutel van de bridge.
/// Eerst wordt %APPDATA%\HueDesk\bridge.json gelezen; bestaat dat niet,
/// dan wordt de koppeling van WinHue overgenomen (%APPDATA%\WinHue\WinHueBridges.set).
/// </summary>
public class BridgeConfig
{
    public string Ip { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Name { get; set; } = "";

    private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static string OwnPath => Path.Combine(AppData, "HueDesk", "bridge.json");
    private static string WinHuePath => Path.Combine(AppData, "WinHue", "WinHueBridges.set");

    public static BridgeConfig? Load()
    {
        try
        {
            if (File.Exists(OwnPath))
            {
                BridgeConfig? own = JsonSerializer.Deserialize<BridgeConfig>(File.ReadAllText(OwnPath));
                if (own != null && !string.IsNullOrWhiteSpace(own.Ip) && !string.IsNullOrWhiteSpace(own.ApiKey))
                    return own;
            }
        }
        catch
        {
            // Kapot bestand: val terug op WinHue of opnieuw koppelen.
        }

        return LoadFromWinHue();
    }

    /// <summary>
    /// Formaat van WinHue: { "BridgeInfo": { "&lt;mac&gt;": { "ip": "...", "apikey": "...", "name": "..." } }, "DefaultBridge": "&lt;mac&gt;" }
    /// </summary>
    public static BridgeConfig? LoadFromWinHue()
    {
        try
        {
            if (!File.Exists(WinHuePath)) return null;
            JsonNode? root = JsonNode.Parse(File.ReadAllText(WinHuePath));
            JsonObject? bridges = root?["BridgeInfo"]?.AsObject();
            if (bridges == null || bridges.Count == 0) return null;

            string? defaultMac = root?["DefaultBridge"]?.GetValue<string>();
            JsonNode? chosen = null;
            if (!string.IsNullOrEmpty(defaultMac) && bridges.ContainsKey(defaultMac))
                chosen = bridges[defaultMac];
            chosen ??= bridges.First().Value;

            string ip = chosen?["ip"]?.GetValue<string>() ?? "";
            string key = chosen?["apikey"]?.GetValue<string>() ?? "";
            if (string.IsNullOrWhiteSpace(ip) || string.IsNullOrWhiteSpace(key)) return null;

            return new BridgeConfig { Ip = ip, ApiKey = key, Name = chosen?["name"]?.GetValue<string>() ?? "Hue Bridge" };
        }
        catch
        {
            return null;
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OwnPath)!);
        File.WriteAllText(OwnPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
