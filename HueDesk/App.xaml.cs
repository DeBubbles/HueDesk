using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HueDesk.Hue;
using HueDesk.Services;
using HueDesk.ViewModels;

namespace HueDesk;

public partial class App : Application
{
    private const string InstanceName = "HueDesk.SingleInstance";
    private const string ShowEventName = "HueDesk.ShowWindow";
    private const string ExitEventName = "HueDesk.Exit";

    public static MainViewModel? MainVm { get; private set; }
    public static AppSettings Settings { get; private set; } = new();
    /// <summary>True als de app echt afsluit (en het venster dus niet naar het systeemvak moet).</summary>
    public static bool IsExiting { get; private set; }

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _exitEvent;
    private MainWindow? _mainWindow;
    private QuickWindow? _quickWindow;
    private TrayIcon? _tray;
    private HotKeys? _hotKeys;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Settings = AppSettings.Load();
        Localization.Loc.Instance.SetLanguage(Settings.Language);

        if (HasArg(e, "--uninstall"))
        {
            RunUninstall();
            return;
        }

        // "--tray" = gestart met Windows: enkel het icoon, geen venster.
        bool startHidden = HasArg(e, "--tray");
        bool sameVersionInstalled = Installer.CanInstall && Installer.InstalledVersion == Installer.CurrentVersion;
        bool offerInstall = Installer.CanInstall && !startHidden && !sameVersionInstalled
                            && (Installer.IsInstalled || !Settings.InstallDontAsk);

        // Maar één HueDesk tegelijk: een tweede start toont gewoon het bestaande venster.
        _instanceMutex = new Mutex(true, InstanceName, out bool isFirst);
        if (!isFirst)
        {
            // Nieuwe versie gedownload terwijl HueDesk draait: de oude laten afsluiten zodat we kunnen bijwerken.
            if (!(offerInstall && Installer.IsInstalled && TakeOverRunningInstance()))
            {
                SignalRunningInstance(ShowEventName);
                Shutdown();
                return;
            }
        }

        if (sameVersionInstalled && !startHidden)
        {
            // Een losse kopie van dezelfde versie die al geïnstalleerd is: gewoon de geïnstalleerde starten.
            ReleaseInstance();
            Installer.StartInstalled();
            Shutdown();
            return;
        }

        if (offerInstall)
        {
            var dialog = new InstallWindow();
            dialog.ShowDialog();
            if (dialog.Installed)
            {
                ReleaseInstance();
                Installer.StartInstalled();
                Shutdown();
                return;
            }
            if (!Installer.IsInstalled && dialog.DontAskAgain)
            {
                Settings.InstallDontAsk = true; // installeren kan nog via Instellingen
                Settings.Save();
            }
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        var listener = new Thread(() =>
        {
            var handles = new WaitHandle[] { _showEvent, _exitEvent };
            while (true)
            {
                int which = WaitHandle.WaitAny(handles);
                if (IsExiting) return;
                if (which == 0) Dispatcher.BeginInvoke(new Action(ShowMainWindow));
                else Dispatcher.BeginInvoke(new Action(ExitApp));
            }
        }) { IsBackground = true };
        listener.Start();

        try { Autostart.RefreshPath(); } catch { /* geen toegang tot het register: niet erg */ }

        MainVm = new MainViewModel();
        _mainWindow = new MainWindow(MainVm);
        MainWindow = _mainWindow;
        _quickWindow = new QuickWindow(MainVm);
        _quickWindow.OpenMainRequested += ShowMainWindow;

        _tray = new TrayIcon();
        _tray.LeftClick += () => _quickWindow.Toggle();
        _tray.OpenRequested += ShowMainWindow;
        _tray.SettingsRequested += () =>
        {
            ShowMainWindow();
            MainVm.OpenSettingsCommand.Execute(null);
        };
        _tray.AllOffRequested += () => MainVm.AllOffCommand.Execute(null);
        _tray.ExitRequested += ExitApp;

        _hotKeys = new HotKeys();
        string? hotKeyError = RegisterHotKeys();

        if (!startHidden) _mainWindow.Show();

        await MainVm.StartAsync();
        if (hotKeyError != null) MainVm.ShowMessage(hotKeyError);
    }

    private static bool HasArg(StartupEventArgs e, string arg) =>
        e.Args.Any(a => a.Equals(arg, StringComparison.OrdinalIgnoreCase));

    // ===== Installeren en verwijderen =====

    private static void SignalRunningInstance(string eventName)
    {
        try { EventWaitHandle.OpenExisting(eventName).Set(); } catch { /* draait niet (meer) */ }
    }

    /// <summary>Vraagt de draaiende HueDesk om af te sluiten en neemt het daarna over. False als dat niet lukt.</summary>
    private bool TakeOverRunningInstance()
    {
        SignalRunningInstance(ExitEventName);
        try
        {
            return _instanceMutex!.WaitOne(TimeSpan.FromSeconds(10));
        }
        catch (AbandonedMutexException)
        {
            return true; // de andere is afgesloten zonder de mutex vrij te geven: nu is hij van ons
        }
    }

    private void ReleaseInstance()
    {
        try { _instanceMutex?.ReleaseMutex(); } catch { /* niet van ons */ }
        _instanceMutex?.Dispose();
        _instanceMutex = null;
    }

    /// <summary>Gestart door Windows-instellingen → Apps → HueDesk → Verwijderen.</summary>
    private void RunUninstall()
    {
        MessageBoxResult answer = MessageBox.Show(Localization.Loc.T("uninstall_confirm"), "HueDesk",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            _instanceMutex = new Mutex(true, InstanceName, out bool isFirst);
            if (!isFirst) TakeOverRunningInstance();
            Installer.Uninstall();
            ReleaseInstance();
            MessageBox.Show(Localization.Loc.T("uninstall_done"), "HueDesk", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        Shutdown();
    }

    /// <summary>Na installeren vanuit Instellingen: deze kopie sluiten en de geïnstalleerde starten.</summary>
    public static void RestartInstalled()
    {
        if (Current is not App app) return;
        IsExiting = true;
        app._hotKeys?.Dispose();
        app._tray?.Dispose();
        app.ReleaseInstance();
        Installer.StartInstalled();
        app._showEvent?.Set();
        app.Shutdown();
    }

    // ===== Sneltoetsen =====

    /// <summary>Sneltoetsen opnieuw registreren volgens de instellingen. Geeft een foutmelding of null.</summary>
    public static string? ApplyHotKeys() => (Current as App)?.RegisterHotKeys();

    /// <summary>Tijdelijk uitzetten, bv. terwijl je in Instellingen een nieuwe combinatie intikt.</summary>
    public static void SuspendHotKeys() => (Current as App)?._hotKeys?.UnregisterAll();

    private string? RegisterHotKeys()
    {
        if (_hotKeys == null) return null;
        _hotKeys.UnregisterAll();
        var failed = new List<string>();
        TryRegister(Settings.QuickPanelHotKey, () => _quickWindow?.Toggle(), failed);
        TryRegister(Settings.AllOffHotKey, () => MainVm?.AllOffCommand.Execute(null), failed);
        return failed.Count == 0
            ? null
            : Localization.Loc.T("hk_in_use", string.Join($" {Localization.Loc.T("and")} ", failed));
    }

    private void TryRegister(string text, Action action, List<string> failed)
    {
        if (string.IsNullOrWhiteSpace(text)) return; // uitgezet
        if (!HotKeys.TryParse(text, out ModifierKeys mods, out Key key) || !_hotKeys!.Register(mods, key, action))
            failed.Add(text);
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null) return;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized) _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    /// <summary>Wordt aangeroepen als het hoofdvenster naar het systeemvak verdwijnt.</summary>
    public void OnHiddenToTray()
    {
        if (Settings.TrayHintShown) return;
        string hint = string.IsNullOrWhiteSpace(Settings.QuickPanelHotKey)
            ? Localization.Loc.T("tray_hint")
            : Localization.Loc.T("tray_hint_hotkey", Settings.QuickPanelHotKey);
        _tray?.ShowHint(Localization.Loc.T("tray_hint_title"), hint);
        Settings.TrayHintShown = true;
        Settings.Save();
    }

    /// <summary>Venster gesloten terwijl "sluiten naar systeemvak" uit staat.</summary>
    public void ExitFromWindow() => ExitApp();

    private void ExitApp()
    {
        IsExiting = true;
        _hotKeys?.Dispose();
        _tray?.Dispose();
        _showEvent?.Set(); // luisterthread laten stoppen
        ReleaseInstance(); // een nieuwe versie die op ons wacht, kan meteen verder
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotKeys?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Fout onderaan het venster tonen in plaats van de app te laten crashen.</summary>
    public static void ShowError(Exception ex)
    {
        string text = ex is System.Net.Http.HttpRequestException or TaskCanceledException
            ? Localization.Loc.T("no_connection_short")
            : ex.Message;

        if (Current?.Dispatcher.CheckAccess() == false)
            Current.Dispatcher.Invoke(() => MainVm?.ShowMessage(text));
        else
            MainVm?.ShowMessage(text);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowError(e.Exception);
        e.Handled = true;
    }
}
