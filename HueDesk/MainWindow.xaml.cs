using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using HueDesk.ViewModels;

namespace HueDesk;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        SourceInitialized += (s, e) => UseDarkTitleBar();
        Closing += OnClosing;

        // Muis: terug/verder-knoppen (XButton1/XButton2).
        PreviewMouseDown += (s, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1) { vm.GoBack(); e.Handled = true; }
            else if (e.ChangedButton == MouseButton.XButton2) { vm.GoForward(); e.Handled = true; }
        };

        PreviewKeyDown += (s, e) =>
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys mods = Keyboard.Modifiers;
            if (vm.HandleKey(mods, key)) { e.Handled = true; return; }

            // Toetsenbord: Alt+pijl links/rechts, zoals in een browser.
            if (mods == ModifierKeys.Alt && key == Key.Left) { vm.GoBack(); e.Handled = true; }
            else if (mods == ModifierKeys.Alt && key == Key.Right) { vm.GoForward(); e.Handled = true; }
        };
    }

    /// <summary>Sluiten = verbergen naar het systeemvak, tenzij de app echt afsluit.</summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (App.IsExiting) return;
        if (!App.Settings.CloseToTray)
        {
            ((App)Application.Current).ExitFromWindow();
            return;
        }
        e.Cancel = true;
        Hide();
        ((App)Application.Current).OnHiddenToTray();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Donkere titelbalk op Windows 10 (20H1+) en Windows 11.</summary>
    private void UseDarkTitleBar()
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        }
        catch
        {
            // Oudere Windows-versie: gewoon de standaard titelbalk.
        }
    }
}
