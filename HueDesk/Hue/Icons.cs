namespace HueDesk.Hue;

/// <summary>
/// Kiest een icoon op basis van het "archetype" dat de bridge meegeeft voor rooms en lampen.
/// De afbeeldingen uit de Hue-app zitten niet in de API (en zijn van Philips), dus HueDesk tekent
/// eigen lijniconen. Elk icoon is een SVG-achtig pad op een raster van 24x24, getekend met
/// afgeronde lijnen (zie Controls/LineIcon.cs).
/// </summary>
public static class Icons
{
    // ===== Rooms =====
    public const string Home = "M4 11 L12 4 L20 11 M6 9.5 V20 H18 V9.5 M10 20 V15 H14 V20";
    public const string Sofa = "M5 11 V8 A2 2 0 0 1 7 6 H17 A2 2 0 0 1 19 8 V11 M3 18 V13 A2 2 0 0 1 7 13 V15 H17 V13 A2 2 0 0 1 21 13 V18 Z M5 18 V20 M19 18 V20";
    public const string Bed = "M3 5 V20 M3 15 H21 V20 M3 11 H9 V15 M9 12 H18 A3 3 0 0 1 21 15";
    public const string Pot = "M4 10 H20 V16 A4 4 0 0 1 16 20 H8 A4 4 0 0 1 4 16 Z M2 10 H4 M20 10 H22 M9 7 V5 M12 7 V4 M15 7 V5";
    public const string Dining = "M5 3 V8 A2 2 0 0 0 9 8 V3 M7 3 V21 M17 3 C14.5 4 14.5 10 17 11 V21 M17 3 V11";
    public const string Bath = "M3 12 H21 V14 A6 6 0 0 1 15 20 H9 A6 6 0 0 1 3 14 Z M6 12 V6 A2 2 0 0 1 10 6 M7 20 L6 22 M17 20 L18 22";
    public const string Toilet = "M6 3 H11 V11 H6 Z M4 11 H20 A8 8 0 0 1 12 18 V21 M8 21 H16";
    public const string Monitor = "M3 5 H21 V16 H3 Z M9 20 H15 M12 16 V20";
    public const string Tv = "M3 7 H21 V19 H3 Z M8 3 L12 7 L16 3";
    public const string Door = "M6 21 V4 A1 1 0 0 1 7 3 H17 A1 1 0 0 1 18 4 V21 M4 21 H20 M14.5 12 V12.01";
    public const string Stairs = "M3 20 H8 V15 H13 V10 H18 V5 H21";
    public const string Car = "M4 16 L5.5 10.5 A2 2 0 0 1 7.4 9 H16.6 A2 2 0 0 1 18.5 10.5 L20 16 M3 16 H21 V19 H3 Z M7 19 V21 M17 19 V21";
    public const string Tree = "M12 3 A5 5 0 0 1 17 8 C17 11 15 13 12 13 C9 13 7 11 7 8 A5 5 0 0 1 12 3 Z M12 13 V21 M8 21 H16";
    public const string Plant = "M8 14 H16 L15 21 H9 Z M12 14 V8 M12 8 C12 5 14 3 17 3 C17 6 15 8 12 8 Z M12 10 C12 8 10 6 8 6 C8 8 10 10 12 10 Z";
    public const string Dumbbell = "M6 7 V17 M3 9 V15 M18 7 V17 M21 9 V15 M6 12 H18";
    public const string Star = "M12 3 L14.6 8.3 L20.5 9.2 L16.3 13.3 L17.3 19.1 L12 16.3 L6.7 19.1 L7.7 13.3 L3.5 9.2 L9.4 8.3 Z";
    public const string Gamepad = "M7 8 H17 A4 4 0 0 1 21 12 V13 A3 3 0 0 1 15.5 14.6 L14 13 H10 L8.5 14.6 A3 3 0 0 1 3 13 V12 A4 4 0 0 1 7 8 Z M7 10.5 V13.5 M5.5 12 H8.5 M16 11 V11.01 M18 13 V13.01";
    public const string Music = "M9 17 V5 L20 3 V15 M9 17 A3 3 0 1 1 6 14 A3 3 0 0 1 9 17 Z M20 15 A3 3 0 1 1 17 12 A3 3 0 0 1 20 15 Z";
    public const string Book = "M3 5 H9 A3 3 0 0 1 12 8 V20 A2 2 0 0 0 10 18 H3 Z M21 5 H15 A3 3 0 0 0 12 8 V20 A2 2 0 0 1 14 18 H21 Z";
    public const string Washer = "M5 3 H19 V21 H5 Z M5 7 H19 M12 10 A4 4 0 1 0 12 18 A4 4 0 1 0 12 10 Z";
    public const string Box = "M3 7 L12 3 L21 7 V17 L12 21 L3 17 Z M3 7 L12 11 L21 7 M12 11 V21";
    public const string Waves = "M2 16 C4 16 4 14.5 6 14.5 S8 16 10 16 S12 14.5 14 14.5 S16 16 18 16 S20 14.5 22 14.5 M2 20 C4 20 4 18.5 6 18.5 S8 20 10 20 S12 18.5 14 18.5 S16 20 18 20 S20 18.5 22 18.5 M8 12 V5 A2 2 0 0 1 12 5 M16 12 V5";
    public const string Flame = "M12 3 C15 7 18 9 18 14 A6 6 0 0 1 6 14 C6 11 8 10 9 8 C10 10 11 11 12 11 C12 8 11 6 12 3 Z";
    public const string Bridge = "M6 3 H18 A3 3 0 0 1 21 6 V18 A3 3 0 0 1 18 21 H6 A3 3 0 0 1 3 18 V6 A3 3 0 0 1 6 3 Z M12 8.5 A3.5 3.5 0 1 0 12 15.5 A3.5 3.5 0 1 0 12 8.5 Z";
    public const string Zone = "M4 4 H11 V11 H4 Z M13 4 H20 V11 H13 Z M4 13 H11 V20 H4 Z M13 13 H20 V20 H13 Z";

    // ===== Lampen =====
    public const string Bulb = "M9 18 H15 M10 21 H14 M12 3 A6 6 0 0 0 8.5 13.9 C9.1 14.4 9.5 15.1 9.5 15.9 V16 H14.5 V15.9 C14.5 15.1 14.9 14.4 15.5 13.9 A6 6 0 0 0 12 3 Z";
    public const string Candle = "M10 10 H14 V21 H10 Z M12 3 C13.5 5 13.5 7 12 8 C10.5 7 10.5 5 12 3 Z";
    public const string Spot = "M8 3 H16 L14.5 12 H9.5 Z M12 15 V17 M7 21 H17";
    public const string Pendant = "M12 2 V8 M5 15 C5 11 8 8 12 8 S19 11 19 15 Z M10 18 H14";
    public const string Ceiling = "M3 6 H21 M6 6 C6 10 9 12 12 12 S18 10 18 6 M12 15 V16 M7.5 14 L7 15 M16.5 14 L17 15";
    public const string TableLamp = "M8 4 H16 L19 12 H5 Z M12 12 V20 M8 20 H16";
    public const string FloorLamp = "M8 3 H16 L18 9 H6 Z M12 9 V21 M8 21 H16";
    public const string Tube = "M10.5 3.5 A1.5 1.5 0 0 1 13.5 3.5 V17.5 A1.5 1.5 0 0 1 10.5 17.5 Z M7 21 H17 M12 19 V21";
    public const string PlayBar = "M10 3 H14 A1 1 0 0 1 15 4 V17 A1 1 0 0 1 14 18 H10 A1 1 0 0 1 9 17 V4 A1 1 0 0 1 10 3 Z M8 21 H16 M12 18 V21";
    public const string Strip = "M3 15 C6 15 6 9 9 9 S12 15 15 15 S18 9 21 9 M3 15 V15.01 M9 9 V9.01 M15 15 V15.01 M21 9 V9.01";
    public const string Go = "M4 15 A8 8 0 0 1 20 15 Z M4 18 H20";
    public const string Bloom = "M6 20 H18 M8 20 L6 10 A6 6 0 0 1 18 10 L16 20";
    public const string Plug = "M9 3 V7 M15 3 V7 M6 7 H18 V11 A6 6 0 0 1 12 17 A6 6 0 0 1 6 11 Z M12 17 V21";
    public const string Lantern = "M9 3 H15 M8 6 H16 V18 H8 Z M10 21 H14 M12 18 V21";
    public const string StringLight = "M2 6 C8 10 16 10 22 6 M6 8.3 V12 M12 9 V13 M18 8.3 V12";
    public const string XmasTree = "M12 2 L18 10 H15 L19 16 H5 L9 10 H6 Z M12 16 V21";

    public static string ForRoom(string? archetype) => archetype switch
    {
        "living_room" or "lounge" => Sofa,
        "kitchen" => Pot,
        "dining" => Dining,
        "bedroom" or "guest_room" => Bed,
        "kids_bedroom" or "nursery" => Star,
        "bathroom" => Bath,
        "toilet" => Toilet,
        "office" or "computer" or "studio" => Monitor,
        "gym" => Dumbbell,
        "recreation" or "man_cave" => Gamepad,
        "tv" => Tv,
        "music" => Music,
        "reading" => Book,
        "hallway" or "front_door" => Door,
        "staircase" or "upstairs" or "downstairs" or "top_floor" or "attic" => Stairs,
        "garage" or "carport" or "driveway" => Car,
        "garden" => Tree,
        "terrace" or "balcony" or "porch" => Plant,
        "barbecue" => Flame,
        "pool" => Waves,
        "laundry_room" => Washer,
        "closet" or "storage" => Box,
        _ => Home
    };

    public static string ForLight(string? archetype)
    {
        string a = archetype ?? "";
        if (a.Contains("lightstrip")) return Strip;
        if (a.Contains("signe") || a.Contains("tube")) return Tube;
        if (a.Contains("play")) return PlayBar;
        if (a.Contains("candle")) return Candle;
        if (a.Contains("spot")) return Spot;
        if (a.Contains("pendant")) return Pendant;
        if (a.Contains("ceiling") || a.Contains("centris")) return Ceiling;
        if (a.Contains("table")) return TableLamp;
        if (a.Contains("floor")) return FloorLamp;
        if (a.Contains("hue_go")) return Go;
        if (a.Contains("bloom") || a.Contains("iris")) return Bloom;
        if (a.Contains("plug")) return Plug;
        if (a.Contains("lantern") || a.Contains("bollard")) return Lantern;
        if (a.Contains("string")) return StringLight;
        if (a.Contains("christmas")) return XmasTree;
        return Bulb;
    }
}
