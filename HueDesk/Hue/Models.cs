using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace HueDesk.Hue;

// Modellen voor de Hue API v2 (CLIP v2). Enkel de velden die HueDesk gebruikt.
// Zie https://developers.meethue.com/develop/hue-api-v2/

public class HueResponse<T>
{
    [JsonPropertyName("errors")] public List<HueError> Errors { get; set; } = new();
    [JsonPropertyName("data")] public List<T> Data { get; set; } = new();
}

public class HueError
{
    [JsonPropertyName("description")] public string Description { get; set; } = "";
}

public class ResourceRef
{
    [JsonPropertyName("rid")] public string Rid { get; set; } = "";
    [JsonPropertyName("rtype")] public string Rtype { get; set; } = "";
}

public class Metadata
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("archetype")] public string? Archetype { get; set; }
}

public class OnState
{
    [JsonPropertyName("on")] public bool On { get; set; }
}

public class Dimming
{
    /// <summary>0-100 (%).</summary>
    [JsonPropertyName("brightness")] public double Brightness { get; set; }
}

public class XY
{
    [JsonPropertyName("x")] public double X { get; set; }
    [JsonPropertyName("y")] public double Y { get; set; }
}

public class Gamut
{
    [JsonPropertyName("red")] public XY? Red { get; set; }
    [JsonPropertyName("green")] public XY? Green { get; set; }
    [JsonPropertyName("blue")] public XY? Blue { get; set; }
}

public class LightColor
{
    [JsonPropertyName("xy")] public XY? Xy { get; set; }
    [JsonPropertyName("gamut")] public Gamut? Gamut { get; set; }
}

public class MirekSchema
{
    [JsonPropertyName("mirek_minimum")] public int Minimum { get; set; } = 153;
    [JsonPropertyName("mirek_maximum")] public int Maximum { get; set; } = 500;
}

public class ColorTemperature
{
    [JsonPropertyName("mirek")] public int? Mirek { get; set; }
    [JsonPropertyName("mirek_valid")] public bool MirekValid { get; set; }
    [JsonPropertyName("mirek_schema")] public MirekSchema? Schema { get; set; }
}

public class GradientPoint
{
    [JsonPropertyName("color")] public LightColor? Color { get; set; }
}

public class Gradient
{
    [JsonPropertyName("points")] public List<GradientPoint> Points { get; set; } = new();
    [JsonPropertyName("points_capable")] public int PointsCapable { get; set; }
}

public class HueLight
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("owner")] public ResourceRef? Owner { get; set; }
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("on")] public OnState? On { get; set; }
    [JsonPropertyName("dimming")] public Dimming? Dimming { get; set; }
    [JsonPropertyName("color")] public LightColor? Color { get; set; }
    [JsonPropertyName("color_temperature")] public ColorTemperature? ColorTemperature { get; set; }
    [JsonPropertyName("gradient")] public Gradient? Gradient { get; set; }
}

public class HueDevice
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("services")] public List<ResourceRef> Services { get; set; } = new();
}

/// <summary>Een room of een zone. Rooms bevatten devices, zones bevatten lights.</summary>
public class HueGroup
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("children")] public List<ResourceRef> Children { get; set; } = new();
    [JsonPropertyName("services")] public List<ResourceRef> Services { get; set; } = new();
}

public class HueGroupedLight
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("owner")] public ResourceRef? Owner { get; set; }
    [JsonPropertyName("on")] public OnState? On { get; set; }
    [JsonPropertyName("dimming")] public Dimming? Dimming { get; set; }
}

public class SceneAction
{
    [JsonPropertyName("on")] public OnState? On { get; set; }
    [JsonPropertyName("dimming")] public Dimming? Dimming { get; set; }
    [JsonPropertyName("color")] public LightColor? Color { get; set; }
    [JsonPropertyName("color_temperature")] public ColorTemperature? ColorTemperature { get; set; }
    [JsonPropertyName("gradient")] public Gradient? Gradient { get; set; }
}

public class SceneLightAction
{
    [JsonPropertyName("target")] public ResourceRef? Target { get; set; }
    [JsonPropertyName("action")] public SceneAction? Action { get; set; }
}

public class SceneStatus
{
    [JsonPropertyName("active")] public string? Active { get; set; }
}

public class HueScene
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("group")] public ResourceRef? Group { get; set; }
    [JsonPropertyName("actions")] public List<SceneLightAction> Actions { get; set; } = new();
    [JsonPropertyName("status")] public SceneStatus? Status { get; set; }
}

/// <summary>
/// Een automation uit de Hue-app (wake up, go to sleep, timer, ...). De <c>configuration</c> is per script anders
/// en wordt daarom als los JSON-object bewaard.
/// </summary>
public class HueBehaviorInstance
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("script_id")] public string ScriptId { get; set; } = "";
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("last_error")] public string? LastError { get; set; }
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("configuration")] public JsonObject? Configuration { get; set; }
    [JsonPropertyName("dependees")] public JsonArray? Dependees { get; set; }
}

/// <summary>Het type automation waarop een <see cref="HueBehaviorInstance"/> gebaseerd is.</summary>
public class HueBehaviorScript
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
}

/// <summary>Een scene op een schema (in de Hue-app: "scene schedule" of slimme scene).</summary>
public class HueSmartScene
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("metadata")] public Metadata? Metadata { get; set; }
    [JsonPropertyName("group")] public ResourceRef? Group { get; set; }
    [JsonPropertyName("week_timeslots")] public JsonArray? WeekTimeslots { get; set; }
    /// <summary>"active" of "inactive".</summary>
    [JsonPropertyName("state")] public string? State { get; set; }
}

/// <summary>Antwoord van https://discovery.meethue.com</summary>
public class DiscoveredBridge
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("internalipaddress")] public string Ip { get; set; } = "";
}
