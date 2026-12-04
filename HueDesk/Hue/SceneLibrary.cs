using System.Text.Json.Nodes;

namespace HueDesk.Hue;

/// <summary>Wat HueDesk over een lamp moet weten om er een scene-actie voor te maken.</summary>
public record LightCapabilities(string Id, bool SupportsColor, bool SupportsWhite, int GradientCapable, int MirekMin, int MirekMax);

/// <summary>Huidige toestand van een lamp, voor "huidige verlichting opslaan".</summary>
public record LightSnapshot(LightCapabilities Light, bool On, double Brightness, XY? Xy, int? Mirek, bool WhiteMode, IReadOnlyList<XY> GradientPoints);

/// <summary>
/// Een sjabloon uit de bibliotheek: ofwel een kleurenpalet, ofwel een witte lichtstand.
/// </summary>
public class SceneTemplate
{
    /// <summary>Vertaalsleutel van de naam (zie Localization/Strings.cs).</summary>
    public string Key { get; init; } = "";
    /// <summary>Kleuren als hex (#RRGGBB). Leeg = witte scene.</summary>
    public IReadOnlyList<string> Palette { get; init; } = Array.Empty<string>();
    public int? Mirek { get; init; }
    public double Brightness { get; init; } = 80;

    public bool IsWhite => Palette.Count == 0;

    public IReadOnlyList<ColorMath.Rgb> PaletteRgb => Palette.Select(ParseHex).ToList();

    private static ColorMath.Rgb ParseHex(string hex)
    {
        hex = hex.TrimStart('#');
        return new ColorMath.Rgb(Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..6], 16));
    }
}

/// <summary>
/// Eigen scene-bibliotheek van HueDesk (de bibliotheek van de Hue-app zit niet in de API).
/// Een scene wordt aangemaakt door de paletkleuren over de lampen van de room te verdelen;
/// gradient-lampen krijgen meerdere kleuren uit het palet.
/// </summary>
public static class SceneLibrary
{
    public static IReadOnlyList<SceneTemplate> Templates { get; } = new List<SceneTemplate>
    {
        // Wit licht
        new() { Key = "tpl.bright", Mirek = 233, Brightness = 100 },
        new() { Key = "tpl.concentrate", Mirek = 200, Brightness = 100 },
        new() { Key = "tpl.read", Mirek = 346, Brightness = 90 },
        new() { Key = "tpl.relax", Mirek = 447, Brightness = 55 },
        new() { Key = "tpl.cozy", Mirek = 500, Brightness = 35 },
        new() { Key = "tpl.nightlight", Mirek = 500, Brightness = 3 },

        // Kleurenpaletten
        new() { Key = "tpl.sunset", Palette = new[] { "#FF5E3A", "#FF9A3C", "#E0457B", "#7B3FA0" }, Brightness = 70 },
        new() { Key = "tpl.ocean", Palette = new[] { "#0077B6", "#00B4D8", "#48CAE4", "#023E8A" }, Brightness = 70 },
        new() { Key = "tpl.forest", Palette = new[] { "#2D6A4F", "#52B788", "#95D5B2", "#B7E4C7" }, Brightness = 65 },
        new() { Key = "tpl.aurora", Palette = new[] { "#00F5A0", "#00D9F5", "#7F5AF0", "#2CB67D" }, Brightness = 60 },
        new() { Key = "tpl.neon", Palette = new[] { "#FF00A8", "#7A00FF", "#00C2FF", "#FF2E63" }, Brightness = 75 },
        new() { Key = "tpl.fireplace", Palette = new[] { "#FF4500", "#FF7F11", "#C1121F", "#FFA62B" }, Brightness = 50 },
        new() { Key = "tpl.spring", Palette = new[] { "#FFB3C6", "#BDE0FE", "#CDEAC0", "#FFF1A8" }, Brightness = 80 },
        new() { Key = "tpl.lavender", Palette = new[] { "#B497D6", "#E2CFEA", "#8E7DBE", "#F1E3F3" }, Brightness = 60 },
        new() { Key = "tpl.tropical", Palette = new[] { "#FFBE0B", "#FB5607", "#FF006E", "#3A86FF" }, Brightness = 80 },
        new() { Key = "tpl.gaming", Palette = new[] { "#8338EC", "#3A86FF", "#FF006E", "#06D6A0" }, Brightness = 85 },
    };

    /// <summary>Scene-acties volgens een sjabloon.</summary>
    public static JsonArray BuildActions(SceneTemplate template, IReadOnlyList<LightCapabilities> lights)
    {
        var actions = new JsonArray();
        IReadOnlyList<ColorMath.Rgb> palette = template.PaletteRgb;

        for (int i = 0; i < lights.Count; i++)
        {
            LightCapabilities light = lights[i];
            var action = new JsonObject
            {
                ["on"] = new JsonObject { ["on"] = true },
                ["dimming"] = new JsonObject { ["brightness"] = template.Brightness }
            };

            if (template.IsWhite || !light.SupportsColor)
            {
                // Witte scene, of een lamp die geen kleur kan: warm wit (of de mirek van het sjabloon).
                if (light.SupportsWhite)
                    action["color_temperature"] = new JsonObject { ["mirek"] = ClampMirek(template.Mirek ?? 400, light) };
            }
            else if (light.GradientCapable > 1)
            {
                // Gradient-lamp: standaard 3 paletkleuren, telkens wat verschoven zodat lampen niet identiek zijn.
                int count = Math.Min(light.GradientCapable, 3);
                var points = new JsonArray();
                for (int p = 0; p < count; p++)
                    points.Add(new JsonObject { ["color"] = XyNode(ColorMath.RgbToXy(palette[(i + p) % palette.Count])) });
                action["gradient"] = new JsonObject { ["points"] = points };
            }
            else
            {
                action["color"] = XyNode(ColorMath.RgbToXy(palette[i % palette.Count]));
            }

            actions.Add(Target(light.Id, action));
        }
        return actions;
    }

    /// <summary>Scene-acties die de huidige toestand van de lampen vastleggen.</summary>
    public static JsonArray BuildActionsFromCurrent(IEnumerable<LightSnapshot> snapshots)
    {
        var actions = new JsonArray();
        foreach (LightSnapshot s in snapshots)
        {
            var action = new JsonObject { ["on"] = new JsonObject { ["on"] = s.On } };
            if (s.On)
            {
                action["dimming"] = new JsonObject { ["brightness"] = Math.Round(Math.Max(1, s.Brightness), 1) };
                if (s.WhiteMode && s.Mirek != null && s.Light.SupportsWhite)
                {
                    action["color_temperature"] = new JsonObject { ["mirek"] = ClampMirek(s.Mirek.Value, s.Light) };
                }
                else if (s.Light.GradientCapable > 1 && s.GradientPoints.Count > 1)
                {
                    var points = new JsonArray();
                    foreach (XY p in s.GradientPoints) points.Add(new JsonObject { ["color"] = XyNode(p) });
                    action["gradient"] = new JsonObject { ["points"] = points };
                }
                else if (s.Xy != null && s.Light.SupportsColor)
                {
                    action["color"] = XyNode(s.Xy);
                }
            }
            actions.Add(Target(s.Light.Id, action));
        }
        return actions;
    }

    private static JsonObject Target(string lightId, JsonObject action) => new()
    {
        ["target"] = new JsonObject { ["rid"] = lightId, ["rtype"] = "light" },
        ["action"] = action
    };

    private static JsonObject XyNode(XY xy) =>
        new() { ["xy"] = new JsonObject { ["x"] = Math.Round(xy.X, 4), ["y"] = Math.Round(xy.Y, 4) } };

    private static int ClampMirek(int mirek, LightCapabilities l) => Math.Max(l.MirekMin, Math.Min(l.MirekMax, mirek));
}
