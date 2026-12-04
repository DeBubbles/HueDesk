using System.ComponentModel;
using System.Globalization;

namespace HueDesk.Localization;

public record LanguageOption(string Code, string Name);

/// <summary>
/// Vertalingen. In XAML: Text="{l:T rooms}". In C#: Loc.T("rooms") of Loc.T("lights_on_many", 3).
/// Van taal wisselen werkt meteen: alle bindings op de indexer worden opnieuw gelezen.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    public static IReadOnlyList<LanguageOption> Languages { get; } = new[]
    {
        new LanguageOption("en", "English"),
        new LanguageOption("nl", "Nederlands"),
        new LanguageOption("fr", "Français"),
        new LanguageOption("de", "Deutsch")
    };

    public const string DefaultLanguage = "en";

    private int _index;
    public string Language => Languages[_index].Code;

    /// <summary>Wordt aangeroepen na het wisselen van taal, voor teksten die in code opgebouwd worden.</summary>
    public static event Action? LanguageChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Get(key);

    public static string T(string key) => Instance.Get(key);

    public static string T(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Instance.Get(key), args);

    public void SetLanguage(string? code)
    {
        int index = Math.Max(0, Languages.ToList().FindIndex(l => l.Code == code));
        if (index == _index && code != null) return;
        _index = index;
        try { CultureInfo.CurrentUICulture = new CultureInfo(Language); } catch { /* niet erg */ }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke();
    }

    private string Get(string key)
    {
        if (!Strings.Table.TryGetValue(key, out string[]? values)) return key;
        if (_index < values.Length && !string.IsNullOrEmpty(values[_index])) return values[_index];
        return values[0]; // Engels als terugval
    }
}
