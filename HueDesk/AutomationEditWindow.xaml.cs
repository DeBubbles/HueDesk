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

    public AutomationEditWindow(AutomationEdit edit)
    {
        InitializeComponent();
        _edit = edit;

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

    private void Save_Click(object sender, RoutedEventArgs e)
    {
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
