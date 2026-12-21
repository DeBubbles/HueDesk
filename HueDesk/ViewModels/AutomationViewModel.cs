using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using System.Windows.Input;
using HueDesk.Hue;
using HueDesk.Localization;

namespace HueDesk.ViewModels;

/// <summary>
/// Eén automation uit de Hue-app: een <c>behavior_instance</c> (wake up, go to sleep, timer, ...)
/// of een <c>smart_scene</c> (scene op een schema). Kan aan/uit gezet en verwijderd worden.
/// </summary>
public class AutomationViewModel : ObservableObject
{
    private readonly HueClient _client;
    private DateTime _lastUserChange = DateTime.MinValue;

    // Ruwe gegevens; de leesbare teksten worden bij elke vraag opgebouwd, zodat ze meewisselen met de taal.
    private JsonNode? _details;
    private string? _scriptName;
    private string? _status;
    private string? _lastError;
    private string _roomNames = "";

    public string Id { get; }
    public bool IsSmartScene { get; }

    /// <summary>Rooms en zones waar deze automation bij hoort (leeg = hele huis of onbekend).</summary>
    public HashSet<string> RoomIds { get; private set; } = new();

    private string _name = "";
    public string Name { get => _name; private set => SetProperty(ref _name, value); }

    public string Summary => AutomationText.Summarize(_details, IsSmartScene);
    public bool HasSummary => Summary.Length > 0;
    public string RoomsText => _roomNames.Length > 0 ? _roomNames : Loc.T("home");

    public bool HasError => _status == "errored";
    public string ErrorText => Loc.T("automation_error", string.IsNullOrWhiteSpace(_lastError) ? "?" : _lastError!);

    /// <summary>Naam van het type automation (bv. "Wake up with light"), als dat anders is dan de eigen naam.</summary>
    public string? ScriptName => _scriptName != null && !string.Equals(_scriptName, Name, StringComparison.OrdinalIgnoreCase) ? _scriptName : null;

    private bool _isEnabled;
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (!SetProperty(ref _isEnabled, value)) return;
            _lastUserChange = DateTime.Now;
            _ = Send(() => IsSmartScene ? _client.SetSmartSceneEnabledAsync(Id, value) : _client.SetBehaviorEnabledAsync(Id, value));
        }
    }

    public AutomationViewModel(HueClient client, string id, bool isSmartScene)
    {
        _client = client;
        Id = id;
        IsSmartScene = isSmartScene;
    }

    private JsonObject? _config;

    /// <summary>Tijden en dagen van deze automation kunnen hier aangepast worden (enkel bij vaste tijdstippen).</summary>
    public bool CanEdit => !IsSmartScene && AutomationEditor.CanEdit(_config);

    /// <summary>Huidige waarden voor het bewerk-venster, of null als deze automation niet bewerkbaar is.</summary>
    public AutomationEdit? BuildEdit() => IsSmartScene ? null : AutomationEditor.Read(Name, _config);

    /// <summary>Stuurt de aangepaste waarden naar de bridge. De bestaande configuratie blijft behouden, enkel naam, tijden en dagen veranderen.</summary>
    public async Task ApplyEditAsync(AutomationEdit edit)
    {
        if (_config == null) return;
        JsonObject? updated = AutomationEditor.Apply(_config, edit);
        if (updated == null) throw new HueException(Loc.T("edit_invalid"));

        string name = edit.Name.Trim();
        if (name.Length == 0) name = Name;
        if (name.Length > 32) name = name[..32];

        await _client.UpdateBehaviorInstanceAsync(Id, name, updated);
        // Meteen tonen; de volgende verversing bevestigt het met wat de bridge echt heeft.
        _config = updated;
        _details = updated;
        Name = name;
        RaiseTexts();
    }

    public void Update(HueBehaviorInstance instance, string? scriptName, HashSet<string> roomIds, string roomNames)
    {
        _config = instance.Configuration;
        _details = instance.Configuration;
        _scriptName = scriptName;
        _status = instance.Status;
        _lastError = instance.LastError;
        Apply(instance.Metadata?.Name is { Length: > 0 } n ? n : scriptName ?? Loc.T("default_automation"),
            instance.Enabled, roomIds, roomNames);
    }

    public void Update(HueSmartScene scene, HashSet<string> roomIds, string roomNames)
    {
        _config = null;
        _details = scene.WeekTimeslots;
        _scriptName = null;
        _status = null;
        _lastError = null;
        Apply(scene.Metadata?.Name is { Length: > 0 } n ? n : Loc.T("default_automation"),
            scene.State == "active", roomIds, roomNames);
    }

    private void Apply(string name, bool enabled, HashSet<string> roomIds, string roomNames)
    {
        Name = name;
        RoomIds = roomIds;
        _roomNames = roomNames;
        // Net door de gebruiker omgezet: even de lokale stand laten staan, de bridge is dan mogelijk nog niet bij.
        if ((DateTime.Now - _lastUserChange).TotalSeconds >= 3) SetProperty(ref _isEnabled, enabled, nameof(IsEnabled));
        RaiseTexts();
    }

    /// <summary>Teksten die in code opgebouwd worden opnieuw lezen (na het wisselen van taal of een update).</summary>
    public void RaiseTexts()
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasSummary));
        OnPropertyChanged(nameof(RoomsText));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ErrorText));
        OnPropertyChanged(nameof(ScriptName));
        OnPropertyChanged(nameof(CanEdit));
    }

    public Task DeleteAsync() =>
        IsSmartScene ? _client.DeleteSmartSceneAsync(Id) : _client.DeleteBehaviorInstanceAsync(Id);

    private static async Task Send(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { App.ShowError(ex); }
    }

    /// <summary>Zet <paramref name="target"/> in dezelfde volgorde als <paramref name="desired"/>, zonder alles te vervangen.</summary>
    public static void SyncOrdered(ObservableCollection<AutomationViewModel> target, IReadOnlyList<AutomationViewModel> desired)
    {
        foreach (AutomationViewModel old in target.Where(a => !desired.Contains(a)).ToList())
            target.Remove(old);

        for (int i = 0; i < desired.Count; i++)
        {
            int index = target.IndexOf(desired[i]);
            if (index < 0) target.Insert(i, desired[i]);
            else if (index != i) target.Move(index, i);
        }
    }
}

/// <summary>
/// De configuratie van een automation verschilt per script en is nauwelijks gedocumenteerd.
/// Daarom zoeken we generiek naar tijden, dagen en verwijzingen naar rooms, in plaats van een vast model.
/// </summary>
internal static class AutomationText
{
    private static readonly string[] DayOrder = { "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday" };
    private static readonly string[] DayKeys = { "day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat", "day_sun" };

    /// <summary>Bv. "07:00 · Every day" of "Sunset · Mon, Wed".</summary>
    public static string Summarize(JsonNode? details, bool isSmartScene)
    {
        if (details == null) return "";

        var times = new List<string>();
        CollectTimes(details, times);
        times = times.Distinct().ToList();
        if (isSmartScene) times = times.OrderBy(t => t, StringComparer.Ordinal).ToList();
        if (times.Count > 4) times = times.Take(4).ToList();

        var parts = new List<string>();
        if (times.Count > 0) parts.Add(string.Join(isSmartScene ? " · " : " – ", times));
        else if (!isSmartScene && FindDurationMinutes(details) is int minutes) parts.Add(Loc.T("minutes", minutes));

        string? days = DaysText(FindDays(details));
        if (days != null) parts.Add(days);
        return string.Join(" · ", parts);
    }

    /// <summary>Alle ids van rooms/zones/lampen/... waar de configuratie naar verwijst.</summary>
    public static IEnumerable<(string Rid, string Rtype)> CollectRefs(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["rid"] is JsonValue rid && obj["rtype"] is JsonValue rtype &&
                    rid.TryGetValue(out string? r) && rtype.TryGetValue(out string? t) && r != null && t != null)
                    yield return (r, t);
                foreach (var child in obj)
                    foreach (var found in CollectRefs(child.Value))
                        yield return found;
                break;
            case JsonArray arr:
                foreach (JsonNode? item in arr)
                    foreach (var found in CollectRefs(item))
                        yield return found;
                break;
        }
    }

    private static void CollectTimes(JsonNode? node, List<string> times)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["type"] is JsonValue typeValue && typeValue.TryGetValue(out string? type) && type is "sunrise" or "sunset")
                {
                    times.Add(Loc.T(type));
                    return;
                }
                if (GetInt(obj["hour"]) is int hour && GetInt(obj["minute"]) is int minute)
                {
                    times.Add($"{hour:00}:{minute:00}");
                    return;
                }
                // De bridge levert de velden alfabetisch, dus "end_at" komt vóór "start_at": begin altijd eerst.
                foreach (var child in obj.OrderBy(c => c.Key == "start_at" ? 0 : c.Key == "end_at" ? 2 : 1))
                    CollectTimes(child.Value, times);
                break;
            case JsonArray arr:
                foreach (JsonNode? item in arr) CollectTimes(item, times);
                break;
        }
    }

    private static List<string>? FindDays(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (string key in new[] { "recurrence_days", "recurrence" })
                {
                    if (obj[key] is JsonArray arr)
                        return arr.Select(d => (d as JsonValue)?.TryGetValue(out string? s) == true ? s : null)
                                  .Where(s => s != null).Select(s => s!.ToLowerInvariant()).ToList();
                }
                foreach (var child in obj)
                    if (FindDays(child.Value) is { } found) return found;
                break;
            case JsonArray arr:
                foreach (JsonNode? item in arr)
                    if (FindDays(item) is { } found) return found;
                break;
        }
        return null;
    }

    private static string? DaysText(List<string>? days)
    {
        if (days == null || days.Count == 0) return null;
        var set = days.Where(d => DayOrder.Contains(d)).ToHashSet();
        if (set.Count == 0) return null;
        if (set.Count == 7) return Loc.T("days_every");
        if (set.Count == 5 && DayOrder.Take(5).All(set.Contains)) return Loc.T("days_weekdays");
        if (set.Count == 2 && set.Contains("saturday") && set.Contains("sunday")) return Loc.T("days_weekend");
        return string.Join(", ", DayOrder.Select((d, i) => (d, i)).Where(x => set.Contains(x.d)).Select(x => Loc.T(DayKeys[x.i])));
    }

    private static int? FindDurationMinutes(JsonNode node)
    {
        if (node is JsonObject obj && obj["duration"] is JsonObject duration && GetInt(duration["seconds"]) is int seconds && seconds > 0)
            return Math.Max(1, (int)Math.Round(seconds / 60.0));
        return null;
    }

    private static int? GetInt(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue(out int i) ? i : null;
}
