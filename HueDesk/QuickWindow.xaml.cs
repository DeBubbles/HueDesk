using System.Windows;
using System.Windows.Input;
using HueDesk.ViewModels;

namespace HueDesk;

/// <summary>Klein paneel rechtsonder, boven de taakbalk. Verdwijnt zodra je ergens anders klikt.</summary>
public partial class QuickWindow : Window
{
    private DateTime _hiddenAt = DateTime.MinValue;

    public event Action? OpenMainRequested;

    public QuickWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Deactivated += (s, e) => HidePanel();
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape) HidePanel();
        };
    }

    public void Toggle()
    {
        if (IsVisible)
        {
            HidePanel();
            return;
        }
        // Klik op het tray-icoon maakt het paneel eerst inactief (en dus verborgen):
        // niet meteen opnieuw tonen, anders kan je het met een klik op het icoon nooit sluiten.
        if ((DateTime.Now - _hiddenAt).TotalMilliseconds < 300) return;
        ShowPanel();
    }

    public void ShowPanel()
    {
        Show();
        UpdateLayout();
        Rect area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 4;
        Top = area.Bottom - ActualHeight - 4;
        Activate();
    }

    private void HidePanel()
    {
        if (!IsVisible) return;
        _hiddenAt = DateTime.Now;
        Hide();
    }

    private void OpenMain_Click(object sender, RoutedEventArgs e)
    {
        HidePanel();
        OpenMainRequested?.Invoke();
    }
}
