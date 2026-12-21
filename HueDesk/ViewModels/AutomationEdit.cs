using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HueDesk.ViewModels;

/// <summary>De velden die in het bewerk-venster van een automation aangepast kunnen worden.</summary>
public class AutomationEdit
{
    public static readonly string[] DayOrder = { "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday" };

    public string Name { get; set; } = "";
    public string Start { get; set; } = "";

    /// <summary>Eindtijd, of null als deze automation er geen heeft (of een zonsopgang/-ondergang als eindtijd).</summary>
    public string? End { get; set; }

    /// <summary>Maandag t/m zondag. Alleen van toepassing als <see cref="HasDays"/>.</summary>
    public bool[] Days { get; set; } = new bool[7];
    public bool HasDays { get; set; }

    public bool HasEnd => End != null;

    // Alleen bij een nieuwe automation: waar en welke scene.
    public string RoomId { get; set; } = "";
    public bool IsZone { get; set; }
    public string SceneId { get; set; } = "";

    /// <summary>De lampen kunnen gekozen worden (de automation hoort bij precies één room of zone).</summary>
    public bool CanPickLights { get; set; }

    /// <summary>Gekozen lampen (resource-ids), of null voor de hele room.</summary>
    public HashSet<string>? LightIds { get; set; }

    /// <summary>Beginwaarden voor een nieuwe automation: elke dag van 07:00 tot 22:00.</summary>
    public static AutomationEdit NewDefaults() => new()
    {
        Start = "07:00",
        End = "22:00",
        HasDays = true,
        Days = Enumerable.Repeat(true, 7).ToArray()
    };

    /// <summary>Leest "7:30", "07:30" of "7.30".</summary>
    public static bool TryParseTime(string? text, out int hour, out int minute)
    {
        hour = minute = 0;
        Match m = Regex.Match((text ?? "").Trim(), @"^(\d{1,2})[:.](\d{2})$");
        if (!m.Success) return false;
        hour = int.Parse(m.Groups[1].Value);
        minute = int.Parse(m.Groups[2].Value);
        return hour is >= 0 and <= 23 && minute is >= 0 and <= 59;
    }
}

/// <summary>
/// Leest en schrijft de aanpasbare delen van een automation die op vaste tijden werkt
/// (<c>when_extended</c> met begin en einde, of <c>when</c> met één tijd). Al het andere in de configuratie blijft ongemoeid.
/// </summary>
internal static class AutomationEditor
{
    private sealed record Located(JsonObject When, JsonObject Start, JsonObject? End);

    public static bool CanEdit(JsonObject? config) => config != null && Locate(config) != null;

    public static AutomationEdit? Read(string name, JsonObject? config)
    {
        Located? found = config == null ? null : Locate(config);
        if (found == null) return null;

        var edit = new AutomationEdit
        {
            Name = name,
            Start = Format(found.Start),
            End = found.End == null ? null : Format(found.End)
        };

        // Lampen: alleen als de automation bij precies één room of zone hoort.
        if (config!["where"] is JsonArray where && where.Count == 1 && where[0] is JsonObject target &&
            target["group"] is JsonObject group && group["rid"] is JsonValue rid && rid.TryGetValue(out string? roomId) && roomId != null)
        {
            edit.CanPickLights = true;
            edit.RoomId = roomId;
            edit.IsZone = group["rtype"] is JsonValue rt && rt.TryGetValue(out string? rtype) && rtype == "zone";
            if (target["items"] is JsonArray items)
            {
                var ids = items.OfType<JsonObject>()
                    .Where(i => i["rtype"] is JsonValue t && t.TryGetValue(out string? s) && s == "light")
                    .Select(i => i["rid"] is JsonValue r && r.TryGetValue(out string? id) ? id : null)
                    .Where(id => id != null).Select(id => id!).ToHashSet();
                if (ids.Count > 0) edit.LightIds = ids;
            }
        }

        if (found.When["recurrence_days"] is JsonArray days)
        {
            edit.HasDays = true;
            var set = days.Select(d => (d as JsonValue)?.TryGetValue(out string? s) == true ? s : null).ToHashSet();
            for (int i = 0; i < 7; i++) edit.Days[i] = set.Contains(AutomationEdit.DayOrder[i]);
        }
        return edit;
    }

    /// <summary>Geeft een nieuwe, volledige configuratie terug met de aanpassingen erin. De oorspronkelijke blijft ongewijzigd.</summary>
    public static JsonObject? Apply(JsonObject config, AutomationEdit edit)
    {
        var clone = (JsonObject)config.DeepClone();
        Located? found = Locate(clone);
        if (found == null) return null;

        if (!AutomationEdit.TryParseTime(edit.Start, out int sh, out int sm)) return null;
        found.Start["hour"] = sh;
        found.Start["minute"] = sm;

        if (found.End != null && edit.End != null)
        {
            if (!AutomationEdit.TryParseTime(edit.End, out int eh, out int em)) return null;
            found.End["hour"] = eh;
            found.End["minute"] = em;
        }

        if (edit.HasDays && found.When["recurrence_days"] is JsonArray)
        {
            var days = new JsonArray();
            for (int i = 0; i < 7; i++)
                if (edit.Days[i]) days.Add(AutomationEdit.DayOrder[i]);
            found.When["recurrence_days"] = days;
        }

        // Lampen staan zowel bij "what" (wat aan gaat) als bij "where" (waar); allebei gelijk houden.
        if (edit.CanPickLights && clone["where"] is JsonArray where && where.Count == 1 && where[0] is JsonObject target)
        {
            SetItems(target, edit.LightIds);
            if (clone["what"] is JsonArray what && what.Count == 1 && what[0] is JsonObject action)
                SetItems(action, edit.LightIds);
        }
        return clone;
    }

    /// <summary>Beperkt een doel tot bepaalde lampen, of haalt de beperking weg (null = hele room).</summary>
    private static void SetItems(JsonObject target, HashSet<string>? lightIds)
    {
        if (lightIds == null)
        {
            target.Remove("items");
            return;
        }
        var items = new JsonArray();
        foreach (string id in lightIds)
            items.Add(new JsonObject { ["rid"] = id, ["rtype"] = "light" });
        target["items"] = items;
    }

    /// <summary>Script waarop automations in HueDesk gebaseerd worden: een scene op vaste tijden en dagen aanzetten.</summary>
    public const string SceneTimerScriptId = "7238c707-8693-4f19-9095-ccdc1444d228";

    /// <summary>Bouwt de configuratie van een nieuwe "scene op vaste tijden"-automation, in dezelfde vorm als de Hue-app die maakt.</summary>
    public static JsonObject? Create(AutomationEdit edit)
    {
        if (!AutomationEdit.TryParseTime(edit.Start, out int sh, out int sm) ||
            !AutomationEdit.TryParseTime(edit.End, out int eh, out int em) ||
            edit.RoomId.Length == 0 || edit.SceneId.Length == 0)
            return null;

        JsonObject Group() => new() { ["rid"] = edit.RoomId, ["rtype"] = edit.IsZone ? "zone" : "room" };
        JsonObject At(int h, int m) => new()
        {
            ["time_point"] = new JsonObject
            {
                ["time"] = new JsonObject { ["hour"] = h, ["minute"] = m },
                ["type"] = "time"
            }
        };

        var days = new JsonArray();
        for (int i = 0; i < 7; i++)
            if (edit.Days[i]) days.Add(AutomationEdit.DayOrder[i]);

        var what = new JsonObject
        {
            ["group"] = Group(),
            ["recall"] = new JsonObject { ["rid"] = edit.SceneId, ["rtype"] = "scene" }
        };
        var where = new JsonObject { ["group"] = Group() };
        SetItems(what, edit.LightIds);
        SetItems(where, edit.LightIds);

        return new JsonObject
        {
            ["what"] = new JsonArray(what),
            ["when_extended"] = new JsonObject
            {
                ["start_at"] = At(sh, sm),
                ["end_at"] = At(eh, em),
                ["recurrence_days"] = days
            },
            ["where"] = new JsonArray(where)
        };
    }

    private static Located? Locate(JsonObject config)
    {
        JsonObject? when = config["when_extended"] as JsonObject;
        JsonObject? start, end = null;
        if (when != null)
        {
            start = FixedTime(when["start_at"]);
            end = FixedTime(when["end_at"]);
        }
        else
        {
            when = config["when"] as JsonObject;
            start = FixedTime(when);
        }

        if (when == null || start == null) return null;
        return new Located(when, start, end);
    }

    /// <summary>Het tijd-object ({hour, minute}) van een vast tijdstip; null bij zonsopgang/-ondergang of als het ontbreekt.</summary>
    private static JsonObject? FixedTime(JsonNode? holder)
    {
        if (holder is not JsonObject h || h["time_point"] is not JsonObject point) return null;
        if (point["type"] is JsonValue t && t.TryGetValue(out string? type) && type != "time") return null;
        if (point["time"] is not JsonObject time) return null;
        return time["hour"] is JsonValue && time["minute"] is JsonValue ? time : null;
    }

    private static string Format(JsonObject time) =>
        $"{(int)time["hour"]!:00}:{(int)time["minute"]!:00}";
}
