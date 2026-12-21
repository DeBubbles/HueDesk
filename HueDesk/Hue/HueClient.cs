using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HueDesk.Hue;

/// <summary>
/// Kleine client voor de Hue API v2 (CLIP v2) op de lokale bridge.
/// De bridge gebruikt een eigen (self-signed) certificaat; dat wordt enkel aanvaard
/// voor het IP-adres van de eigen bridge.
/// </summary>
public class HueClient : IDisposable
{
    private readonly HttpClient _http;
    public string Ip { get; }

    public HueClient(string ip, string apiKey)
    {
        Ip = ip;
        _http = CreateHttp(ip);
        _http.BaseAddress = new Uri($"https://{ip}/clip/v2/resource/");
        _http.DefaultRequestHeaders.Add("hue-application-key", apiKey);
    }

    private static HttpClient CreateHttp(string ip)
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (request, cert, chain, errors) =>
                errors == SslPolicyErrors.None ||
                string.Equals(request.RequestUri?.Host, ip, StringComparison.OrdinalIgnoreCase)
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
    }

    public Task<List<HueGroup>> GetRoomsAsync() => GetAsync<HueGroup>("room");
    public Task<List<HueGroup>> GetZonesAsync() => GetAsync<HueGroup>("zone");
    public Task<List<HueDevice>> GetDevicesAsync() => GetAsync<HueDevice>("device");
    public Task<List<HueLight>> GetLightsAsync() => GetAsync<HueLight>("light");
    public Task<List<HueGroupedLight>> GetGroupedLightsAsync() => GetAsync<HueGroupedLight>("grouped_light");
    public Task<List<HueScene>> GetScenesAsync() => GetAsync<HueScene>("scene");

    private async Task<List<T>> GetAsync<T>(string resource)
    {
        HueResponse<T>? resp = await _http.GetFromJsonAsync<HueResponse<T>>(resource);
        if (resp == null) return new List<T>();
        if (resp.Errors.Count > 0 && resp.Data.Count == 0)
            throw new HueException(string.Join(", ", resp.Errors.Select(e => e.Description)));
        return resp.Data;
    }

    // ===== Schrijven =====

    public Task SetLightOnAsync(string id, bool on) => PutAsync($"light/{id}", new JsonObject { ["on"] = new JsonObject { ["on"] = on } });

    public Task SetLightBrightnessAsync(string id, double brightness) =>
        PutAsync($"light/{id}", new JsonObject { ["dimming"] = new JsonObject { ["brightness"] = Clamp(brightness, 1, 100) } });

    public Task SetLightXyAsync(string id, XY xy) =>
        PutAsync($"light/{id}", new JsonObject { ["on"] = new JsonObject { ["on"] = true }, ["color"] = XyNode(xy) });

    public Task SetLightMirekAsync(string id, int mirek) =>
        PutAsync($"light/{id}", new JsonObject { ["on"] = new JsonObject { ["on"] = true }, ["color_temperature"] = new JsonObject { ["mirek"] = mirek } });

    public Task SetLightGradientAsync(string id, IEnumerable<XY> points)
    {
        var arr = new JsonArray();
        foreach (XY p in points) arr.Add(new JsonObject { ["color"] = XyNode(p) });
        return PutAsync($"light/{id}", new JsonObject { ["on"] = new JsonObject { ["on"] = true }, ["gradient"] = new JsonObject { ["points"] = arr } });
    }

    public Task SetGroupOnAsync(string groupedLightId, bool on) =>
        PutAsync($"grouped_light/{groupedLightId}", new JsonObject { ["on"] = new JsonObject { ["on"] = on } });

    public Task SetGroupBrightnessAsync(string groupedLightId, double brightness) =>
        PutAsync($"grouped_light/{groupedLightId}", new JsonObject { ["dimming"] = new JsonObject { ["brightness"] = Clamp(brightness, 1, 100) } });

    public Task RecallSceneAsync(string sceneId) =>
        PutAsync($"scene/{sceneId}", new JsonObject { ["recall"] = new JsonObject { ["action"] = "active" } });

    /// <summary>Maakt een nieuwe scene aan voor een room of zone. Geeft het id van de scene terug.</summary>
    public async Task<string?> CreateSceneAsync(string name, string groupId, bool isZone, JsonArray actions)
    {
        var body = new JsonObject
        {
            ["type"] = "scene",
            ["metadata"] = new JsonObject { ["name"] = name.Length > 32 ? name[..32] : name },
            ["group"] = new JsonObject { ["rid"] = groupId, ["rtype"] = isZone ? "zone" : "room" },
            ["actions"] = actions
        };
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using HttpResponseMessage resp = await _http.PostAsync("scene", content);
        string text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new HueException(Localization.Loc.T("err_create_scene", (int)resp.StatusCode, text));
        return JsonNode.Parse(text)?["data"]?.AsArray().FirstOrDefault()?["rid"]?.GetValue<string>();
    }

    public async Task DeleteSceneAsync(string sceneId)
    {
        using HttpResponseMessage resp = await _http.DeleteAsync($"scene/{sceneId}");
        if (!resp.IsSuccessStatusCode)
            throw new HueException(Localization.Loc.T("err_delete_scene", (int)resp.StatusCode, await resp.Content.ReadAsStringAsync()));
    }

    // ===== Automations =====

    /// <summary>Haalt een resource op en geeft null terug als dat mislukt (bv. oudere bridge zonder deze resource).</summary>
    private async Task<List<T>?> TryGetAsync<T>(string resource)
    {
        try { return await GetAsync<T>(resource); }
        catch { return null; }
    }

    public Task<List<HueBehaviorInstance>?> TryGetBehaviorInstancesAsync() => TryGetAsync<HueBehaviorInstance>("behavior_instance");
    public Task<List<HueBehaviorScript>?> TryGetBehaviorScriptsAsync() => TryGetAsync<HueBehaviorScript>("behavior_script");
    public Task<List<HueSmartScene>?> TryGetSmartScenesAsync() => TryGetAsync<HueSmartScene>("smart_scene");

    public Task SetBehaviorEnabledAsync(string id, bool enabled) =>
        PutAsync($"behavior_instance/{id}", new JsonObject { ["enabled"] = enabled });

    /// <summary>Past naam en configuratie van een automation aan. De configuratie moet volledig zijn (de bridge vervangt ze).</summary>
    public Task UpdateBehaviorInstanceAsync(string id, string name, JsonObject configuration) =>
        PutAsync($"behavior_instance/{id}", new JsonObject
        {
            ["metadata"] = new JsonObject { ["name"] = name },
            ["configuration"] = configuration
        });

    /// <summary>Maakt een nieuwe automation aan (aan) op basis van een script. Geeft het id terug.</summary>
    public async Task<string?> CreateBehaviorInstanceAsync(string scriptId, string name, JsonObject configuration)
    {
        var body = new JsonObject
        {
            ["type"] = "behavior_instance",
            ["script_id"] = scriptId,
            ["enabled"] = true,
            ["metadata"] = new JsonObject { ["name"] = name },
            ["configuration"] = configuration
        };
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using HttpResponseMessage resp = await _http.PostAsync("behavior_instance", content);
        string text = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new HueException(Localization.Loc.T("err_create_automation", (int)resp.StatusCode, text));
        return JsonNode.Parse(text)?["data"]?.AsArray().FirstOrDefault()?["rid"]?.GetValue<string>();
    }

    public Task DeleteBehaviorInstanceAsync(string id) => DeleteAsync($"behavior_instance/{id}");

    public Task SetSmartSceneEnabledAsync(string id, bool enabled) =>
        PutAsync($"smart_scene/{id}", new JsonObject { ["recall"] = new JsonObject { ["action"] = enabled ? "activate" : "deactivate" } });

    public Task DeleteSmartSceneAsync(string id) => DeleteAsync($"smart_scene/{id}");

    private async Task DeleteAsync(string path)
    {
        using HttpResponseMessage resp = await _http.DeleteAsync(path);
        if (!resp.IsSuccessStatusCode)
            throw new HueException(Localization.Loc.T("err_delete_automation", (int)resp.StatusCode, await resp.Content.ReadAsStringAsync()));
    }

    private static JsonObject XyNode(XY xy) =>
        new() { ["xy"] = new JsonObject { ["x"] = Math.Round(xy.X, 4), ["y"] = Math.Round(xy.Y, 4) } };

    private static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));

    private async Task PutAsync(string path, JsonNode body)
    {
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using HttpResponseMessage resp = await _http.PutAsync(path, content);
        if (!resp.IsSuccessStatusCode)
        {
            string text = await resp.Content.ReadAsStringAsync();
            throw new HueException(Localization.Loc.T("err_bridge", (int)resp.StatusCode, text));
        }
    }

    // ===== Koppelen (zonder bestaande sleutel) =====

    /// <summary>Zoekt bridges in je netwerk via de Philips discovery-dienst.</summary>
    public static async Task<List<DiscoveredBridge>> DiscoverAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        return await http.GetFromJsonAsync<List<DiscoveredBridge>>("https://discovery.meethue.com/") ?? new();
    }

    /// <summary>
    /// Vraagt een nieuwe API-sleutel. Werkt enkel binnen ±30 s na het indrukken van de knop op de bridge.
    /// Geeft null terug als de knop nog niet ingedrukt is.
    /// </summary>
    public static async Task<string?> PairAsync(string ip)
    {
        using HttpClient http = CreateHttp(ip);
        var body = new JsonObject { ["devicetype"] = $"huedesk#{Environment.MachineName}" };
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using HttpResponseMessage resp = await http.PostAsync($"https://{ip}/api", content);
        string text = await resp.Content.ReadAsStringAsync();

        JsonNode? first = JsonNode.Parse(text)?.AsArray().FirstOrDefault();
        string? username = first?["success"]?["username"]?.GetValue<string>();
        if (username != null) return username;

        int? errorType = first?["error"]?["type"]?.GetValue<int>();
        if (errorType == 101) return null; // knop niet ingedrukt
        throw new HueException(first?["error"]?["description"]?.GetValue<string>() ?? Localization.Loc.T("err_pair"));
    }

    public void Dispose() => _http.Dispose();
}

public class HueException : Exception
{
    public HueException(string message) : base(message) { }
}
