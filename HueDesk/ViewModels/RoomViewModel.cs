using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using HueDesk.Hue;
using HueDesk.Localization;

namespace HueDesk.ViewModels;

/// <summary>Een room of zone: tegel op het hoofdscherm en het scherm met lampen + scenes.</summary>
public class RoomViewModel : ObservableObject
{
    private readonly HueClient _client;
    private readonly Throttle _briThrottle = new(250);
    private DateTime _lastUserChange = DateTime.MinValue;

    public string Id { get; }
    public bool IsZone { get; }
    public string? GroupedLightId { get; private set; }

    private string _name = "";
    public string Name { get => _name; private set => SetProperty(ref _name, value); }

    private string _icon = Icons.Home;
    /// <summary>Pad van het lijnicoon, op basis van het type room dat je in de Hue-app koos.</summary>
    public string Icon { get => _icon; private set => SetProperty(ref _icon, value); }

    public ObservableCollection<LightViewModel> Lights { get; } = new();

    /// <summary>Na het wisselen van taal: teksten opnieuw laten lezen.</summary>
    public void RaiseTexts()
    {
        OnPropertyChanged(nameof(LightsSummary));
        foreach (LightViewModel light in Lights) light.RaiseTexts();
    }
    public ObservableCollection<SceneViewModel> Scenes { get; } = new();

    /// <summary>Automations die bij deze room of zone horen (dezelfde objecten als op het automations-tabblad).</summary>
    public ObservableCollection<AutomationViewModel> Automations { get; } = new();

    public void SyncAutomations(IReadOnlyList<AutomationViewModel> automations) =>
        AutomationViewModel.SyncOrdered(Automations, automations);

    private bool _isOn;
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (!SetProperty(ref _isOn, value) || GroupedLightId == null) return;
            _lastUserChange = DateTime.Now;
            string id = GroupedLightId;
            foreach (LightViewModel light in Lights) light.ApplyGroupOn(value);
            _ = Send(() => _client.SetGroupOnAsync(id, value));
        }
    }

    private double _brightness = 100;
    public double Brightness
    {
        get => _brightness;
        set
        {
            if (!SetProperty(ref _brightness, value) || GroupedLightId == null) return;
            _lastUserChange = DateTime.Now;
            string id = GroupedLightId;
            _briThrottle.Run(() => _client.SetGroupBrightnessAsync(id, value));
        }
    }

    public string LightsSummary
    {
        get
        {
            int on = Lights.Count(l => l.IsOn);
            if (Lights.Count == 0) return Loc.T("room_no_lights_short");
            if (on == 0) return Loc.T("room_all_off");
            if (on == Lights.Count) return Lights.Count == 1 ? Loc.T("room_light_on") : Loc.T("room_all_on");
            return Loc.T("room_some_on", on, Lights.Count);
        }
    }

    /// <summary>Achtergrond van de tegel: de kleuren van de lampen die aan staan, zoals in de Hue-app.</summary>
    public Brush CardBrush
    {
        get
        {
            List<Color> colors = Lights.Where(l => l.IsOn).Select(l => l.DisplayColor).Distinct().Take(4).ToList();
            if (colors.Count == 0) return Frozen(new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2F)));
            if (colors.Count == 1) colors.Add(Darken(colors[0]));

            var stops = new GradientStopCollection();
            for (int i = 0; i < colors.Count; i++)
                stops.Add(new GradientStop(colors[i], i / (double)(colors.Count - 1)));
            return Frozen(new LinearGradientBrush(stops, 0));
        }
    }

    /// <summary>Tekstkleur op de tegel: donker op lichte kleuren, wit op donkere.</summary>
    public Brush CardForeground
    {
        get
        {
            List<Color> colors = Lights.Where(l => l.IsOn).Select(l => l.DisplayColor).ToList();
            if (colors.Count == 0) return Brushes.White;
            double lum = colors.Average(c => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B);
            return lum > 170 ? new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)) : Brushes.White;
        }
    }

    public ICommand AllOnCommand { get; }
    public ICommand AllOffCommand { get; }

    public RoomViewModel(HueClient client, HueGroup group)
    {
        _client = client;
        Id = group.Id;
        IsZone = group.Type == "zone";
        AllOnCommand = new RelayCommand(() => IsOn = true);
        AllOffCommand = new RelayCommand(() => IsOn = false);
        UpdateGroup(group);
    }

    public void UpdateGroup(HueGroup group)
    {
        Name = group.Metadata?.Name ?? Loc.T("default_room");
        Icon = IsZone ? Icons.Zone : Icons.ForRoom(group.Metadata?.Archetype);
        GroupedLightId = group.Services.FirstOrDefault(s => s.Rtype == "grouped_light")?.Rid;
    }

    public void UpdateState(HueGroupedLight? grouped)
    {
        if (grouped == null || (DateTime.Now - _lastUserChange).TotalSeconds < 3) return;
        SetProperty(ref _isOn, grouped.On?.On ?? false, nameof(IsOn));
        if (grouped.Dimming != null) SetProperty(ref _brightness, Math.Max(1, grouped.Dimming.Brightness), nameof(Brightness));
    }

    /// <summary>Lampen en scenes van deze room bijwerken (bestaande viewmodels hergebruiken).</summary>
    public void SyncLights(IEnumerable<HueLight> lights)
    {
        List<HueLight> list = lights.OrderBy(l => l.Metadata?.Name).ToList();
        foreach (LightViewModel old in Lights.Where(vm => list.All(l => l.Id != vm.Id)).ToList())
        {
            old.Changed -= RaiseVisuals;
            Lights.Remove(old);
        }

        foreach (HueLight light in list)
        {
            LightViewModel? vm = Lights.FirstOrDefault(l => l.Id == light.Id);
            if (vm == null)
            {
                vm = new LightViewModel(_client, light);
                vm.Changed += RaiseVisuals;
                Lights.Add(vm);
            }
            else
            {
                vm.Update(light);
            }
        }
        RaiseVisuals();
    }

    public void SyncScenes(IEnumerable<HueScene> scenes)
    {
        List<HueScene> list = scenes.OrderBy(s => s.Metadata?.Name).ToList();
        foreach (SceneViewModel old in Scenes.Where(vm => list.All(s => s.Id != vm.Id)).ToList())
            Scenes.Remove(old);

        foreach (HueScene scene in list)
        {
            SceneViewModel? vm = Scenes.FirstOrDefault(s => s.Id == scene.Id);
            if (vm == null) Scenes.Add(new SceneViewModel(_client, scene));
            else vm.Update(scene);
        }
    }

    private void RaiseVisuals()
    {
        OnPropertyChanged(nameof(CardBrush));
        OnPropertyChanged(nameof(CardForeground));
        OnPropertyChanged(nameof(LightsSummary));
    }

    private static Color Darken(Color c) => Color.FromRgb((byte)(c.R * 0.6), (byte)(c.G * 0.6), (byte)(c.B * 0.6));

    private static Brush Frozen(Brush b)
    {
        b.Freeze();
        return b;
    }

    private static async Task Send(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { App.ShowError(ex); }
    }
}

public class SceneViewModel : ObservableObject
{
    private readonly HueClient _client;
    public string Id { get; }

    private string _name = "";
    public string Name { get => _name; private set => SetProperty(ref _name, value); }

    private bool _isActive;
    public bool IsActive { get => _isActive; private set => SetProperty(ref _isActive, value); }

    private Brush _previewBrush = Brushes.Gray;
    /// <summary>Kleuren van de scene als verloop, zoals de scene-kaartjes in de Hue-app.</summary>
    public Brush PreviewBrush { get => _previewBrush; private set => SetProperty(ref _previewBrush, value); }

    public ICommand RecallCommand { get; }

    public SceneViewModel(HueClient client, HueScene scene)
    {
        _client = client;
        Id = scene.Id;
        RecallCommand = new RelayCommand(async () =>
        {
            await _client.RecallSceneAsync(Id);
            IsActive = true;
        });
        Update(scene);
    }

    public void Update(HueScene scene)
    {
        Name = scene.Metadata?.Name ?? Loc.T("default_scene");
        IsActive = scene.Status?.Active is "static" or "dynamic_palette";

        var colors = new List<Color>();
        foreach (SceneLightAction a in scene.Actions)
        {
            SceneAction? act = a.Action;
            if (act == null || act.On?.On == false) continue;
            if (act.Gradient?.Points.Count > 0)
            {
                foreach (GradientPoint p in act.Gradient.Points.Where(p => p.Color?.Xy != null))
                    colors.Add(ToColor(ColorMath.XyToRgb(p.Color!.Xy!)));
            }
            else if (act.Color?.Xy != null) colors.Add(ToColor(ColorMath.XyToRgb(act.Color.Xy)));
            else if (act.ColorTemperature?.Mirek != null) colors.Add(ToColor(ColorMath.MirekToRgb(act.ColorTemperature.Mirek.Value)));
        }

        colors = colors.Distinct().Take(5).ToList();
        if (colors.Count == 0) colors.Add(Color.FromRgb(0x55, 0x55, 0x5A));
        if (colors.Count == 1) colors.Add(colors[0]);

        var stops = new GradientStopCollection();
        for (int i = 0; i < colors.Count; i++) stops.Add(new GradientStop(colors[i], i / (double)(colors.Count - 1)));
        var brush = new LinearGradientBrush(stops, 0);
        brush.Freeze();
        PreviewBrush = brush;
    }

    private static Color ToColor(ColorMath.Rgb c) => Color.FromRgb(c.R, c.G, c.B);
}
