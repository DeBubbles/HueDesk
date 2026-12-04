using System.Drawing;
using System.Windows.Forms;

namespace HueDesk.Services;

/// <summary>
/// Icoon naast de klok (systeemvak).
/// Linksklik: snelpaneel met je rooms. Rechtsklik: menu met openen, instellingen, alles uit, afsluiten.
/// Gebruikt NotifyIcon van Windows Forms, want WPF heeft zelf geen systeemvak-icoon.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripItem _open, _settings, _allOff, _exit;

    private void UpdateTexts()
    {
        _open.Text = HueDesk.Localization.Loc.T("open_huedesk");
        _settings.Text = HueDesk.Localization.Loc.T("settings");
        _allOff.Text = HueDesk.Localization.Loc.T("hk_alloff");
        _exit.Text = HueDesk.Localization.Loc.T("quit");
    }

    public event Action? LeftClick;
    public event Action? OpenRequested;
    public event Action? SettingsRequested;
    public event Action? AllOffRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkColors()),
            ForeColor = Color.FromArgb(0xF2, 0xF2, 0xF2),
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9.5f)
        };
        _open = menu.Items.Add("", null, (s, e) => OpenRequested?.Invoke());
        _settings = menu.Items.Add("", null, (s, e) => SettingsRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        _allOff = menu.Items.Add("", null, (s, e) => AllOffRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        _exit = menu.Items.Add("", null, (s, e) => ExitRequested?.Invoke());
        UpdateTexts();
        HueDesk.Localization.Loc.LanguageChanged += UpdateTexts;

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "HueDesk",
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left) LeftClick?.Invoke();
        };
    }

    public void ShowHint(string title, string text) => _icon.ShowBalloonTip(4000, title, text, ToolTipIcon.None);

    private static Icon LoadIcon()
    {
        var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"));
        // Kleine variant (16 px) kiezen, of 20/24 px bij een hogere schaal van het scherm.
        return info != null ? new Icon(info.Stream, SystemInformation.SmallIconSize) : SystemIcons.Application;
    }

    public void Dispose()
    {
        HueDesk.Localization.Loc.LanguageChanged -= UpdateTexts;
        _icon.Visible = false;
        _icon.Dispose();
    }

    /// <summary>Donkere kleuren voor het rechtsklikmenu.</summary>
    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Back = Color.FromArgb(0x1E, 0x1E, 0x22);
        private static readonly Color Hover = Color.FromArgb(0x2E, 0x2E, 0x35);
        private static readonly Color Line = Color.FromArgb(0x34, 0x34, 0x3A);

        public override Color ToolStripDropDownBackground => Back;
        public override Color MenuBorder => Line;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color SeparatorDark => Line;
        public override Color SeparatorLight => Back;
        public override Color CheckBackground => Hover;
        public override Color CheckSelectedBackground => Hover;
    }
}
