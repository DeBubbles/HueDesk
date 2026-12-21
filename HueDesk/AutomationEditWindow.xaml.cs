using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using HueDesk.Localization;
using HueDesk.ViewModels;

namespace HueDesk;

/// <summary>Kleine dialoog om naam, tijden en dagen van een automation aan te passen.</summary>
public partial class AutomationEditWindow : Window
{
    private static readonly string[] DayKeys = { "day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat", "day_sun" };

    private readonly AutomationEdit _edit;
    private readonly ToggleButton[] _days = new ToggleButton[7];

    private readonly IReadOnlyList<RoomViewModel>? _rooms;
    private RoomViewModel? _room;
    private SceneViewModel? _scene;

    private RoomViewModel? _lightsRoom;
    private readonly List<(LightViewModel Light, ToggleButton Chip)> _lightChips = new();

    /// <param name="rooms">Alleen voor een nieuwe automation: de rooms/zones waaruit gekozen kan worden.</param>
    /// <param name="editRoom">Alleen bij bewerken: de room of zone van de automation, om de lampen te kunnen kiezen.</param>
    public AutomationEditWindow(AutomationEdit edit, IReadOnlyList<RoomViewModel>? rooms = null, RoomViewModel? editRoom = null)
    {
        InitializeComponent();
        _edit = edit;
        _rooms = rooms;

        if (rooms == null && editRoom != null && edit.CanPickLights) ShowLights(editRoom, edit.LightIds);

        if (rooms != null)
        {
            TitleText.Text = Loc.T("add_automation");
            ScenePanel.Visibility = Visibility.Visible;
            if (rooms.Count > 1)
            {
                RoomPanel.Visibility = Visibility.Visible;
                foreach (RoomViewModel room in rooms)
                {
                    var chip = new RadioButton { Style = (Style)FindResource("ChoiceChip"), GroupName = "room", Content = room.Name };
                    chip.Checked += (s, e) => SelectRoom(room);
                    RoomRow.Children.Add(chip);
                }
            }
            else
            {
                SelectRoom(rooms[0]);
            }
        }

        NameBox.Text = edit.Name;
        StartBox.Text = edit.Start;
        EndPanel.Visibility = edit.HasEnd ? Visibility.Visible : Visibility.Collapsed;
        EndBox.Text = edit.End ?? "";

        DaysPanel.Visibility = edit.HasDays ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < 7; i++)
        {
            var chip = new ToggleButton
            {
                Style = (Style)FindResource("DayChip"),
                Content = Loc.T(DayKeys[i]),
                IsChecked = edit.Days[i]
            };
            _days[i] = chip;
            DayRow.Children.Add(chip);
        }

        Loaded += (s, e) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void SelectRoom(RoomViewModel room)
    {
        _room = room;
        _scene = null;
        SceneRow.Children.Clear();
        foreach (SceneViewModel scene in room.Scenes)
        {
            var chip = new RadioButton { Style = (Style)FindResource("ChoiceChip"), GroupName = "scene", Content = scene.Name };
            chip.Checked += (s, e) => _scene = scene;
            SceneRow.Children.Add(chip);
        }
        NoScenesText.Visibility = room.Scenes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowLights(room, null);
    }

    /// <summary>Toont de lampen van de room als knoppen. <paramref name="selected"/> null = allemaal aan.</summary>
    private void ShowLights(RoomViewModel room, HashSet<string>? selected)
    {
        _lightsRoom = room;
        _lightChips.Clear();
        LightRow.Children.Clear();
        foreach (LightViewModel light in room.Lights)
        {
            var chip = new ToggleButton
            {
                Style = (Style)FindResource("LightChip"),
                Content = light.Name,
                IsChecked = selected == null || selected.Contains(light.Id)
            };
            _lightChips.Add((light, chip));
            LightRow.Children.Add(chip);
        }
        // Bij één lamp valt er niets te kiezen.
        LightsPanel.Visibility = room.Lights.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_rooms != null && (_room == null || _scene == null))
        {
            ShowError(_room != null && _room.Scenes.Count == 0 ? Loc.T("room_no_scenes_hint") : Loc.T("pick_scene_error"));
            return;
        }

        if (!AutomationEdit.TryParseTime(StartBox.Text, out _, out _) ||
            (_edit.HasEnd && !AutomationEdit.TryParseTime(EndBox.Text, out _, out _)))
        {
            ShowError(Loc.T("time_invalid"));
            return;
        }
        if (_edit.HasDays && _days.All(d => d.IsChecked != true))
        {
            ShowError(Loc.T("days_required"));
            return;
        }

        // Lampen: alle gekozen = hele room (geen beperking); minstens één is nodig.
        bool lightsShown = LightsPanel.Visibility == Visibility.Visible && _lightsRoom != null;
        if (lightsShown)
        {
            List<LightViewModel> chosen = _lightChips.Where(c => c.Chip.IsChecked == true).Select(c => c.Light).ToList();
            if (chosen.Count == 0)
            {
                ShowError(Loc.T("lights_required"));
                return;
            }
            _edit.LightIds = chosen.Count == _lightChips.Count ? null : chosen.Select(l => l.Id).ToHashSet();
        }
        else if (_rooms != null)
        {
            _edit.LightIds = null;
        }

        if (_rooms != null)
        {
            _edit.RoomId = _room!.Id;
            _edit.IsZone = _room.IsZone;
            _edit.SceneId = _scene!.Id;
            if (string.IsNullOrWhiteSpace(NameBox.Text)) NameBox.Text = _scene.Name; // standaard: naam van de scene
        }

        _edit.Name = NameBox.Text;
        _edit.Start = StartBox.Text.Trim();
        if (_edit.HasEnd) _edit.End = EndBox.Text.Trim();
        for (int i = 0; i < 7; i++) _edit.Days[i] = _days[i].IsChecked == true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) DialogResult = false;
        base.OnKeyDown(e);
    }
}
