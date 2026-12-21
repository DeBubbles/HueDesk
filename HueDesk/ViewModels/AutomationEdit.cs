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
        return clone;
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
