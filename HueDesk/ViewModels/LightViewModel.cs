using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using HueDesk.Hue;
using HueDesk.Localization;

namespace HueDesk.ViewModels;

public class LightViewModel : ObservableObject
{
    private readonly HueClient _client;
    private readonly Throttle _briThrottle = new(250);
    private readonly Throttle _colorThrottle = new(250);
    private DateTime _lastUserChange = DateTime.MinValue;

    public string Id { get; }

    private string _name = "";
    public string Name { get => _name; private set => SetProperty(ref _name, value); }

    private string _icon = Icons.Bulb;
    public string Icon { get => _icon; private set => SetProperty(ref _icon, value); }

    private bool _isOn;
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (!SetProperty(ref _isOn, value)) return;
            Touch();
            OnPropertyChanged(nameof(DisplayBrush));
            Changed?.Invoke();
            _ = Send(() => _client.SetLightOnAsync(Id, value));
        }
    }

    private double _brightness = 100;
    /// <summary>1-100 %</summary>
    public double Brightness
    {
        get => _brightness;
        set
        {
            if (!SetProperty(ref _brightness, value)) return;
            Touch();
            _briThrottle.Run(() => _client.SetLightBrightnessAsync(Id, value));
        }
    }

    public bool SupportsColor { get; private set; }
    public bool SupportsWhite { get; private set; }
    public int MirekMin { get; private set; } = 153;
    public int MirekMax { get; private set; } = 500;

    private int _mirek = 366;
    public int Mirek { get => _mirek; private set => SetProperty(ref _mirek, value); }

    private XY? _xy;
    public XY? Xy { get => _xy; private set => SetProperty(ref _xy, value); }

    private bool _inWhiteMode;

    /// <summary>Huidige kleur van de lamp (volle helderheid), voor tegels en het kleurwiel.</summary>
    public Color DisplayColor
    {
        get
        {
            ColorMath.Rgb rgb = _inWhiteMode || Xy == null ? ColorMath.MirekToRgb(Mirek) : ColorMath.XyToRgb(Xy);
            return Color.FromRgb(rgb.R, rgb.G, rgb.B);
        }
    }

    public Brush DisplayBrush => IsOn ? CreateLightBrush() : new SolidColorBrush(Color.FromRgb(0x2E, 0x2E, 0x33));

    // ===== Gradient (lampen met meerdere kleuren, bv. Signe / Play gradient) =====

    public int GradientCapable { get; private set; }
    public bool IsGradient => GradientCapable > 1;
    public ObservableCollection<GradientPointViewModel> GradientPoints { get; } = new();

    /// <summary>Bv. "3 van max. 5 punten".</summary>
    public string PointsSummary => Loc.T("points_summary", GradientPoints.Count, GradientCapable);

    public void RaiseTexts() => OnPropertyChanged(nameof(PointsSummary));

    private GradientPointViewModel? _selectedPoint;
    /// <summary>Geselecteerd punt; null = het kleurwiel kleurt de hele lamp in één kleur.</summary>
    public GradientPointViewModel? SelectedPoint
    {
        get => _selectedPoint;
        set
        {
            if (_selectedPoint != null) _selectedPoint.IsSelected = false;
            SetProperty(ref _selectedPoint, value);
            if (_selectedPoint != null) _selectedPoint.IsSelected = true;
            OnPropertyChanged(nameof(PickerColor));
        }
    }

    /// <summary>Kleur waar de marker op het kleurwiel moet staan.</summary>
    public Color PickerColor => SelectedPoint?.Color ?? DisplayColor;

    /// <summary>Parameter: System.Windows.Media.Color van het kleurwiel.</summary>
    public ICommand PickColorCommand { get; }
    /// <summary>Parameter: int (mirek) van de wit-strook.</summary>
    public ICommand PickMirekCommand { get; }
    public ICommand SelectPointCommand { get; }
    public ICommand SelectWholeLightCommand { get; }
    public ICommand AddPointCommand { get; }
    public ICommand RemovePointCommand { get; }

    /// <summary>Wordt aangeroepen als aan/uit of kleur verandert, zodat de room-tegel mee kan kleuren.</summary>
    public event Action? Changed;

    public LightViewModel(HueClient client, HueLight light)
    {
        _client = client;
        Id = light.Id;
        GradientPoints.CollectionChanged += (s, e) => OnPropertyChanged(nameof(PointsSummary));
        PickColorCommand = new RelayCommand(p =>
        {
            if (p is Color c) PickColor(ColorMath.RgbToXy(new ColorMath.Rgb(c.R, c.G, c.B)));
            return Task.CompletedTask;
        });
        PickMirekCommand = new RelayCommand(p =>
        {
            if (p is int m) PickMirek(m);
            return Task.CompletedTask;
        });
        SelectPointCommand = new RelayCommand(p => { SelectedPoint = p as GradientPointViewModel; return Task.CompletedTask; });
        SelectWholeLightCommand = new RelayCommand(() => SelectedPoint = null);
        AddPointCommand = new RelayCommand(AddPoint, () => IsGradient && GradientPoints.Count < GradientCapable);
        RemovePointCommand = new RelayCommand(RemovePoint, () => IsGradient && GradientPoints.Count > 2);
        Update(light, force: true);
    }

    /// <summary>Nieuwe toestand van de bridge overnemen (polling). Recente eigen wijzigingen niet overschrijven.</summary>
    public void Update(HueLight light, bool force = false)
    {
        Name = light.Metadata?.Name ?? Loc.T("default_light");
        Icon = Icons.ForLight(light.Metadata?.Archetype);
        SupportsColor = light.Color != null;
        SupportsWhite = light.ColorTemperature != null;
        if (light.ColorTemperature?.Schema != null)
        {
            MirekMin = light.ColorTemperature.Schema.Minimum;
            MirekMax = light.ColorTemperature.Schema.Maximum;
        }
        GradientCapable = light.Gradient?.PointsCapable ?? 0;

        if (!force && (DateTime.Now - _lastUserChange).TotalSeconds < 3) return;

        SetProperty(ref _isOn, light.On?.On ?? false, nameof(IsOn));
        if (light.Dimming != null) SetProperty(ref _brightness, Math.Max(1, light.Dimming.Brightness), nameof(Brightness));
        if (light.Color?.Xy != null) Xy = light.Color.Xy;
        if (light.ColorTemperature?.Mirek != null) Mirek = light.ColorTemperature.Mirek.Value;
        _inWhiteMode = light.ColorTemperature?.MirekValid == true || light.Color == null;

        if (IsGradient)
        {
            List<XY> points = light.Gradient!.Points.Where(p => p.Color?.Xy != null).Select(p => p.Color!.Xy!).ToList();
            // Enkel vervangen als het aantal verandert, anders gaat de selectie verloren.
            if (points.Count != GradientPoints.Count)
            {
                GradientPoints.Clear();
                for (int i = 0; i < points.Count; i++) GradientPoints.Add(new GradientPointViewModel(i, points[i]));
                SelectedPoint = null;
            }
            else
            {
                for (int i = 0; i < points.Count; i++) GradientPoints[i].Xy = points[i];
            }
            // In gradient-modus is de "kleur" van de lamp het eerste punt.
            if (points.Count > 0) _inWhiteMode = false;
        }

        RaiseColorChanged();
    }

    /// <summary>Room werd aan/uit gezet: lokaal meteen tonen, zonder zelf een request te sturen.</summary>
    public void ApplyGroupOn(bool on)
    {
        Touch();
        SetProperty(ref _isOn, on, nameof(IsOn));
        RaiseColorChanged();
    }

    // ===== Acties vanuit het kleurwiel en de wit-strook =====

    public void PickColor(XY xy)
    {
        Touch();
        _isOn = true;
        OnPropertyChanged(nameof(IsOn));

        if (SelectedPoint != null)
        {
            SelectedPoint.Xy = xy;
            List<XY> points = GradientPoints.Select(p => p.Xy).ToList();
            _colorThrottle.Run(() => _client.SetLightGradientAsync(Id, points));
        }
        else
        {
            Xy = xy;
            _inWhiteMode = false;
            // Hele lamp één kleur: bij een gradient-lamp ook alle punten gelijk zetten in de UI.
            foreach (GradientPointViewModel p in GradientPoints) p.Xy = xy;
            _colorThrottle.Run(() => _client.SetLightXyAsync(Id, xy));
        }
        RaiseColorChanged();
    }

    public void PickMirek(int mirek)
    {
        Touch();
        _isOn = true;
        OnPropertyChanged(nameof(IsOn));
        Mirek = Math.Max(MirekMin, Math.Min(MirekMax, mirek));
        _inWhiteMode = true;
        int value = Mirek;
        _colorThrottle.Run(() => _client.SetLightMirekAsync(Id, value));
        RaiseColorChanged();
    }

    private async Task AddPoint()
    {
        XY last = GradientPoints.LastOrDefault()?.Xy ?? Xy ?? new XY { X = 0.3127, Y = 0.329 };
        if (GradientPoints.Count == 0 && Xy != null)
        {
            // Lamp stond in één kleur: begin met twee punten in die kleur.
            GradientPoints.Add(new GradientPointViewModel(0, Xy));
        }
        GradientPoints.Add(new GradientPointViewModel(GradientPoints.Count, last));
        SelectedPoint = GradientPoints.Last();
        Touch();
        await _client.SetLightGradientAsync(Id, GradientPoints.Select(p => p.Xy).ToList());
        RaiseColorChanged();
    }

    private async Task RemovePoint()
    {
        GradientPointViewModel remove = SelectedPoint ?? GradientPoints.Last();
        GradientPoints.Remove(remove);
        for (int i = 0; i < GradientPoints.Count; i++) GradientPoints[i].Index = i;
        SelectedPoint = null;
        Touch();
        await _client.SetLightGradientAsync(Id, GradientPoints.Select(p => p.Xy).ToList());
        RaiseColorChanged();
    }

    private void Touch() => _lastUserChange = DateTime.Now;

    // ===== Voor het aanmaken van scenes =====

    public LightCapabilities Capabilities => new(Id, SupportsColor, SupportsWhite, GradientCapable, MirekMin, MirekMax);

    public LightSnapshot Snapshot() => new(
        Capabilities, IsOn, Brightness, Xy, Mirek, _inWhiteMode,
        GradientPoints.Select(p => p.Xy).ToList());

    private void RaiseColorChanged()
    {
        OnPropertyChanged(nameof(DisplayColor));
        OnPropertyChanged(nameof(DisplayBrush));
        OnPropertyChanged(nameof(PickerColor));
        OnPropertyChanged(nameof(IsGradient));
        OnPropertyChanged(nameof(PointsSummary));
        OnPropertyChanged(nameof(SupportsColor));
        OnPropertyChanged(nameof(SupportsWhite));
        Changed?.Invoke();
    }

    private Brush CreateLightBrush()
    {
        if (IsGradient && GradientPoints.Count > 1 && !_inWhiteMode)
        {
            var stops = new GradientStopCollection();
            for (int i = 0; i < GradientPoints.Count; i++)
                stops.Add(new GradientStop(GradientPoints[i].Color, i / (double)(GradientPoints.Count - 1)));
            var gradient = new LinearGradientBrush(stops, 0);
            gradient.Freeze();
            return gradient;
        }
        var solid = new SolidColorBrush(DisplayColor);
        solid.Freeze();
        return solid;
    }

    private static async Task Send(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { App.ShowError(ex); }
    }
}

public class GradientPointViewModel : ObservableObject
{
    public GradientPointViewModel(int index, XY xy)
    {
        _index = index;
        _xy = xy;
    }

    private int _index;
    public int Index { get => _index; set => SetProperty(ref _index, value); }

    private XY _xy;
    public XY Xy
    {
        get => _xy;
        set
        {
            _xy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Color));
            OnPropertyChanged(nameof(Brush));
        }
    }

    public Color Color
    {
        get
        {
            ColorMath.Rgb rgb = ColorMath.XyToRgb(Xy);
            return Color.FromRgb(rgb.R, rgb.G, rgb.B);
        }
    }

    public Brush Brush => new SolidColorBrush(Color);

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
}
