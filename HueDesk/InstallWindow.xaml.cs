using System.Windows;
using System.Windows.Input;
using HueDesk.Localization;
using HueDesk.Services;

namespace HueDesk;

/// <summary>Vraagt bij de start of HueDesk zich mag installeren (of een oudere versie bijwerken).</summary>
public partial class InstallWindow : Window
{
    /// <summary>True als er geïnstalleerd is en de geïnstalleerde versie gestart moet worden.</summary>
    public bool Installed { get; private set; }

    /// <summary>"Niet meer vragen" stond aan toen er op "Gewoon starten" geklikt werd.</summary>
    public bool DontAskAgain => DontAskToggle.IsChecked == true;

    /// <summary>Vanuit Instellingen geopend: dan is "niet meer vragen" niet van toepassing.</summary>
    public bool FromSettings
    {
        set { if (value) DontAskRow.Visibility = Visibility.Collapsed; }
    }

    public InstallWindow()
    {
        InitializeComponent();

        string? installedVersion = Installer.InstalledVersion;
        if (Installer.IsInstalled)
        {
            // Er staat al een HueDesk: bijwerken. De snelkoppelingen bestaan al.
            TitleText.Text = Loc.T("update_title");
            BodyText.Text = Loc.T("update_text", installedVersion ?? "?", Installer.CurrentVersion);
            InstallButton.Content = Loc.T("update_button");
            DesktopRow.Visibility = Visibility.Collapsed;
            DontAskRow.Visibility = Visibility.Collapsed; // bijwerken wordt altijd gevraagd
        }
        else
        {
            TitleText.Text = Loc.T("install_title");
            BodyText.Text = Loc.T("install_text");
            InstallButton.Content = Loc.T("install_button");
        }
    }

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            bool update = Installer.IsInstalled;
            Mouse.OverrideCursor = Cursors.Wait;
            Installer.Install(desktopShortcut: !update && DesktopToggle.IsChecked == true);
            Installed = true;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = Loc.T("install_failed", ex.Message);
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => DialogResult = false;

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
