using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HueDesk.Hue;
using HueDesk.Localization;
using HueDesk.Services;

namespace HueDesk.ViewModels;

public enum Screen
{
    Loading,
    Pairing,
    Home,
    Room,
    Settings
}

public class MainViewModel : ObservableObject
{
    private HueClient? _client;
    private readonly DispatcherTimer _pollTimer;
    private bool _refreshing;

    public ObservableCollection<RoomViewModel> Rooms { get; } = new();
    public ObservableCollection<RoomViewModel> Zones { get; } = new();

    // ===== Automations =====

    /// <summary>Alle automations van de bridge (ook die van het hele huis), op naam.</summary>
    public ObservableCollection<AutomationViewModel> Automations { get; } = new();
    private readonly Dictionary<string, AutomationViewModel> _automationVms = new();
    private Dictionary<string, string>? _scriptNames;
    private DateTime _lastAutomationsFetch = DateTime.MinValue;
    private bool _automationsStale = true;

    private bool _showAutomations;
    /// <summary>Tabblad op het hoofdscherm: false = rooms en zones, true = automations.</summary>
    public bool ShowAutomations
    {
        get => _showAutomations;
        private set
        {
            if (!SetProperty(ref _showAutomations, value)) return;
            OnPropertyChanged(nameof(ShowRooms));
        }
    }
    public bool ShowRooms => !_showAutomations;

    public ICommand ShowRoomsCommand { get; }
    public ICommand ShowAutomationsCommand { get; }
    public ICommand AddAutomationCommand { get; }
    public ICommand EditAutomationCommand { get; }
    public ICommand DeleteAutomationCommand { get; }

    private Screen _screen = Screen.Loading;
    public Screen Screen
    {
        get => _screen;
        private set
        {
            if (SetProperty(ref _screen, value)) OnPropertyChanged(nameof(Title));
        }
    }

    private RoomViewModel? _currentRoom;
    public RoomViewModel? CurrentRoom
    {
        get => _currentRoom;
        private set
        {
            if (SetProperty(ref _currentRoom, value)) OnPropertyChanged(nameof(Title));
        }
    }

    public string Title => Screen switch
    {
        Screen.Settings => Loc.T("settings"),
        Screen.Pairing => Loc.T("pair_bridge"),
        _ => CurrentRoom?.Name ?? Loc.T("home")
    };
    public bool HasZones => Zones.Count > 0;

    private LightViewModel? _selectedLight;
    /// <summary>Lamp waarvan het kleurpaneel open staat.</summary>
    public LightViewModel? SelectedLight { get => _selectedLight; set => SetProperty(ref _selectedLight, value); }

    private string _bridgeName = "";
    public string BridgeName { get => _bridgeName; private set => SetProperty(ref _bridgeName, value); }

    private string? _message;
    /// <summary>Foutmelding of info onderaan het venster.</summary>
    public string? Message
    {
        get => _message;
        private set
        {
            _messageKind = MessageKind.Other;
            SetProperty(ref _message, value);
        }
    }

    private enum MessageKind { Other, Connection, HotKey }
    private MessageKind _messageKind;

    private void SetMessage(string? text, MessageKind kind)
    {
        Message = text;
        _messageKind = kind;
    }

    // Koppelen
    private string _pairIp = "";
    public string PairIp { get => _pairIp; set => SetProperty(ref _pairIp, value); }
    private string _pairStatus = "";
    public string PairStatus { get => _pairStatus; private set => SetProperty(ref _pairStatus, value); }

    /// <summary>Gevonden bridges (meestal één). Bij meerdere kies je er een.</summary>
    public ObservableCollection<string> FoundBridges { get; } = new();
    public bool HasMultipleBridges => FoundBridges.Count > 1;

    private bool _isSearching;
    public bool IsSearching { get => _isSearching; private set => SetProperty(ref _isSearching, value); }

    private bool _isPairing;
    /// <summary>HueDesk wacht tot je op de knop van de bridge drukt.</summary>
    public bool IsPairing
    {
        get => _isPairing;
        private set
        {
            if (SetProperty(ref _isPairing, value)) CommandManager.InvalidateRequerySuggested(); // Koppelen-knop bijwerken
        }
    }

    private const int PairSeconds = 60;
    public int PairSecondsTotal => PairSeconds;
    private int _pairSecondsLeft;
    public int PairSecondsLeft
    {
        get => _pairSecondsLeft;
        private set
        {
            if (SetProperty(ref _pairSecondsLeft, value)) OnPropertyChanged(nameof(PairWaitingText));
        }
    }

    public string PairTitle => HasBridge ? Loc.T("reconnect") : Loc.T("welcome");
    public string PairWaitingText => Loc.T("pair_waiting", PairSecondsLeft);

    private CancellationTokenSource? _pairCts;

    public ICommand OpenRoomCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand OpenLightCommand { get; }
    public ICommand CloseLightCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand DiscoverCommand { get; }
    public ICommand PairCommand { get; }
    public ICommand SelectBridgeCommand { get; }
    public ICommand DismissMessageCommand { get; }
    public ICommand AllOffCommand { get; }

    // ===== Instellingen =====

    public ICommand OpenSettingsCommand { get; }
    public ICommand RePairCommand { get; }
    public ICommand CancelPairCommand { get; }

    /// <summary>Er is al een werkende bridge: koppelen mag geannuleerd worden.</summary>
    public bool HasBridge => _client != null;

    public string BridgeIp => _client?.Ip ?? "-";

    public string Version => typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "";
    public string VersionText => Loc.T("version", Version);

    /// <summary>Taalkeuze in de instellingen.</summary>
    public IReadOnlyList<LanguageItemViewModel> Languages { get; }

    public bool StartWithWindows
    {
        get
        {
            try { return Autostart.IsEnabled; }
            catch { return false; }
        }
        set
        {
            try { Autostart.Set(value); }
            catch (Exception ex) { App.ShowError(ex); }
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<HotKeySettingViewModel> HotKeySettings { get; }

    private HotKeySettingViewModel? _recording;

    public bool CloseToTray
    {
        get => App.Settings.CloseToTray;
        set
        {
            App.Settings.CloseToTray = value;
            App.Settings.Save();
            OnPropertyChanged();
        }
    }

    public bool DesktopShortcut
    {
        get => Installer.HasDesktopShortcut;
        set
        {
            try { Installer.SetDesktopShortcut(value); }
            catch (Exception ex) { Message = Loc.T("shortcut_failed", ex.Message); }
            OnPropertyChanged();
        }
    }

    /// <summary>HueDesk draait als los bestand (bv. uit Downloads) en kan geïnstalleerd worden.</summary>
    public bool CanInstall => Installer.CanInstall;
    public ICommand InstallCommand { get; }

    /// <summary>Bv. "3 lampen aan" of "Alles uit", over alle rooms heen.</summary>
    public string LightsOnSummary
    {
        get
        {
            int on = Rooms.SelectMany(r => r.Lights).Where(l => l.IsOn).Select(l => l.Id).Distinct().Count();
            return on switch
            {
                0 => Loc.T("lights_on_none"),
                1 => Loc.T("lights_on_one"),
                _ => Loc.T("lights_on_many", on)
            };
        }
    }

    public bool AnyOn => Rooms.Any(r => r.IsOn);

    // ===== Scene-bibliotheek =====

    private bool _isLibraryOpen;
    public bool IsLibraryOpen { get => _isLibraryOpen; private set => SetProperty(ref _isLibraryOpen, value); }

    private bool _busy;
    public bool Busy { get => _busy; private set => SetProperty(ref _busy, value); }

    private string _newSceneName = "";
    /// <summary>Optionele naam voor de nieuwe scene. Leeg = naam van het sjabloon.</summary>
    public string NewSceneName { get => _newSceneName; set => SetProperty(ref _newSceneName, value); }

    public IReadOnlyList<SceneTemplateViewModel> WhiteTemplates { get; } =
        SceneLibrary.Templates.Where(t => t.IsWhite).Select(t => new SceneTemplateViewModel(t)).ToList();
    public IReadOnlyList<SceneTemplateViewModel> ColorTemplates { get; } =
        SceneLibrary.Templates.Where(t => !t.IsWhite).Select(t => new SceneTemplateViewModel(t)).ToList();

    public ICommand OpenLibraryCommand { get; }
    public ICommand CloseLibraryCommand { get; }
    public ICommand AddTemplateCommand { get; }
    public ICommand SaveCurrentCommand { get; }
    public ICommand DeleteSceneCommand { get; }

    public MainViewModel()
    {
        Languages = Loc.Languages.Select(l => new LanguageItemViewModel(l, SetLanguage)).ToList();
        Loc.LanguageChanged += OnLanguageChanged;

        OpenRoomCommand = new RelayCommand(p =>
        {
            _forward = null;
            CurrentRoom = p as RoomViewModel;
            SelectedLight = null;
            IsLibraryOpen = false;
            Screen = Screen.Room;
            return Task.CompletedTask;
        });
        BackCommand = new RelayCommand(GoHome);
        OpenLightCommand = new RelayCommand(p =>
        {
            IsLibraryOpen = false;
            SelectedLight = p as LightViewModel;
            return Task.CompletedTask;
        });
        CloseLightCommand = new RelayCommand(() => SelectedLight = null);
        RefreshCommand = new RelayCommand(RefreshAsync);
        DiscoverCommand = new RelayCommand(DiscoverAsync);
        PairCommand = new RelayCommand(PairAsync, () => !string.IsNullOrWhiteSpace(PairIp) && !IsPairing);
        SelectBridgeCommand = new RelayCommand(async p =>
        {
            if (p is not string ip) return;
            PairIp = ip;
            await PairAsync();
        });
        FoundBridges.CollectionChanged += (s, e) => OnPropertyChanged(nameof(HasMultipleBridges));
        DismissMessageCommand = new RelayCommand(() => Message = null);
        OpenSettingsCommand = new RelayCommand(() =>
        {
            if (Screen == Screen.Loading || Screen == Screen.Pairing) return;
            _forward = null;
            SelectedLight = null;
            IsLibraryOpen = false;
            CurrentRoom = null;
            Screen = Screen.Settings;
            OnPropertyChanged(nameof(StartWithWindows));
            OnPropertyChanged(nameof(CloseToTray));
            OnPropertyChanged(nameof(DesktopShortcut));
            OnPropertyChanged(nameof(BridgeIp));
        });
        RePairCommand = new RelayCommand(() =>
        {
            _pollTimer.Stop();
            PairIp = _client?.Ip ?? "";
            FoundBridges.Clear();
            PairStatus = Loc.T("pair_click_connect");
            OnPropertyChanged(nameof(HasBridge));
            OnPropertyChanged(nameof(PairTitle));
            Screen = Screen.Pairing;
        });
        CancelPairCommand = new RelayCommand(() =>
        {
            if (_client == null) return;
            StopPairing();
            _pollTimer.Start();
            Screen = Screen.Home;
        });
        HotKeySettings = new List<HotKeySettingViewModel>
        {
            new("hk_quick", () => App.Settings.QuickPanelHotKey, v => App.Settings.QuickPanelHotKey = v, StartRecording, SaveHotKey),
            new("hk_alloff", () => App.Settings.AllOffHotKey, v => App.Settings.AllOffHotKey = v, StartRecording, SaveHotKey)
        };

        InstallCommand = new RelayCommand(() =>
        {
            var dialog = new InstallWindow { Owner = System.Windows.Application.Current.MainWindow, FromSettings = true };
            dialog.ShowDialog();
            if (dialog.Installed) App.RestartInstalled();
        });

        AllOffCommand = new RelayCommand(() =>
        {
            foreach (RoomViewModel room in Rooms.Concat(Zones).Where(r => r.IsOn)) room.IsOn = false;
            RaiseSummary();
        });

        OpenLibraryCommand = new RelayCommand(() =>
        {
            SelectedLight = null;
            NewSceneName = "";
            IsLibraryOpen = true;
        });
        CloseLibraryCommand = new RelayCommand(() => IsLibraryOpen = false);
        AddTemplateCommand = new RelayCommand(async p =>
        {
            if (p is not SceneTemplateViewModel t || CurrentRoom == null) return;
            List<LightCapabilities> lights = CurrentRoom.Lights.Select(l => l.Capabilities).ToList();
            await CreateSceneAsync(t.Name, SceneLibrary.BuildActions(t.Template, lights));
        });
        SaveCurrentCommand = new RelayCommand(async () =>
        {
            if (CurrentRoom == null) return;
            await CreateSceneAsync(Loc.T("my_scene"), SceneLibrary.BuildActionsFromCurrent(CurrentRoom.Lights.Select(l => l.Snapshot())));
        });
        DeleteSceneCommand = new RelayCommand(async p =>
        {
            if (p is not SceneViewModel scene || _client == null) return;
            var answer = System.Windows.MessageBox.Show(
                Loc.T("delete_scene_confirm", scene.Name),
                Loc.T("delete_scene_title"), System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
            if (answer != System.Windows.MessageBoxResult.Yes) return;
            await _client.DeleteSceneAsync(scene.Id);
            await RefreshAsync();
        });

        ShowRoomsCommand = new RelayCommand(() => ShowAutomations = false);
        ShowAutomationsCommand = new RelayCommand(async () =>
        {
            ShowAutomations = true;
            _automationsStale = true; // meteen vers laden bij het openen van het tabblad
            await RefreshAsync();
        });
        AddAutomationCommand = new RelayCommand(async p =>
        {
            if (_client == null) return;
            // Vanuit een room: die room ligt vast. Vanuit het tabblad: kies uit alle rooms en zones.
            List<RoomViewModel> rooms = p is RoomViewModel room ? new() { room } : Rooms.Concat(Zones).ToList();
            if (rooms.Count == 0) return;

            AutomationEdit edit = AutomationEdit.NewDefaults();
            var dialog = new AutomationEditWindow(edit, rooms) { Owner = System.Windows.Application.Current.MainWindow };
            if (dialog.ShowDialog() != true) return;

            JsonObject configuration = AutomationEditor.Create(edit) ?? throw new HueException(Loc.T("edit_invalid"));
            string name = edit.Name.Trim();
            if (name.Length > 32) name = name[..32];
            await _client.CreateBehaviorInstanceAsync(AutomationEditor.SceneTimerScriptId, name, configuration);
            _automationsStale = true;
            await RefreshAsync();
        });
        EditAutomationCommand = new RelayCommand(async p =>
        {
            if (p is not AutomationViewModel automation || automation.BuildEdit() is not AutomationEdit edit) return;
            // Lampen kiezen kan alleen als we de room kennen; anders de lampen van de automation ongemoeid laten.
            RoomViewModel? room = edit.CanPickLights ? Rooms.Concat(Zones).FirstOrDefault(r => r.Id == edit.RoomId) : null;
            if (room == null) edit.CanPickLights = false;

            var dialog = new AutomationEditWindow(edit, null, room) { Owner = System.Windows.Application.Current.MainWindow };
            if (dialog.ShowDialog() != true) return;
            await automation.ApplyEditAsync(edit);
            _automationsStale = true;
            await RefreshAsync();
        }, p => p is AutomationViewModel a && a.CanEdit);
        DeleteAutomationCommand = new RelayCommand(async p =>
        {
            if (p is not AutomationViewModel automation) return;
            var answer = System.Windows.MessageBox.Show(
                Loc.T("delete_automation_confirm", automation.Name),
                Loc.T("delete_automation_title"), System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);
            if (answer != System.Windows.MessageBoxResult.Yes) return;
            await automation.DeleteAsync();
            _automationsStale = true;
            await RefreshAsync();
        });

        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _pollTimer.Tick += async (s, e) => await RefreshAsync();
    }

    public async Task StartAsync()
    {
        BridgeConfig? config = BridgeConfig.Load();
        if (config == null)
        {
            Screen = Screen.Pairing;
            await DiscoverAsync();
            return;
        }
        await ConnectAsync(config);
    }

    private async Task ConnectAsync(BridgeConfig config)
    {
        _client?.Dispose();
        _client = new HueClient(config.Ip, config.ApiKey);
        _scriptNames = null;
        _automationsStale = true;
        _automationVms.Clear();
        Automations.Clear();
        BridgeName = string.IsNullOrWhiteSpace(config.Name) ? config.Ip : config.Name;
        OnPropertyChanged(nameof(HasBridge));
        OnPropertyChanged(nameof(PairTitle));
        OnPropertyChanged(nameof(BridgeIp));
        Screen = Screen.Loading;

        try
        {
            await RefreshAsync(throwOnError: true);
            config.Save(); // werkt de verbinding, dan voortaan ons eigen bestand gebruiken
            Screen = Screen.Home;
            _pollTimer.Start();
        }
        catch (Exception ex)
        {
            PairIp = config.Ip;
            PairStatus = Loc.T("connect_failed", config.Ip, ex.Message);
            Screen = Screen.Pairing;
        }
    }

    private Task RefreshAsync() => RefreshAsync(throwOnError: false);

    private async Task RefreshAsync(bool throwOnError)
    {
        if (_client == null || _refreshing) return;
        _refreshing = true;
        try
        {
            Task<List<HueGroup>> roomsTask = _client.GetRoomsAsync();
            Task<List<HueGroup>> zonesTask = _client.GetZonesAsync();
            Task<List<HueDevice>> devicesTask = _client.GetDevicesAsync();
            Task<List<HueLight>> lightsTask = _client.GetLightsAsync();
            Task<List<HueGroupedLight>> groupedTask = _client.GetGroupedLightsAsync();
            Task<List<HueScene>> scenesTask = _client.GetScenesAsync();
            await Task.WhenAll(roomsTask, zonesTask, devicesTask, lightsTask, groupedTask, scenesTask);

            Dictionary<string, HueDevice> devices = devicesTask.Result.ToDictionary(d => d.Id);
            Dictionary<string, HueLight> lights = lightsTask.Result.ToDictionary(l => l.Id);
            Dictionary<string, HueGroupedLight> grouped = groupedTask.Result.ToDictionary(g => g.Id);
            List<HueScene> scenes = scenesTask.Result;

            Sync(Rooms, roomsTask.Result, devices, lights, grouped, scenes);
            Sync(Zones, zonesTask.Result, devices, lights, grouped, scenes);
            OnPropertyChanged(nameof(HasZones));
            RaiseSummary();

            if (_messageKind == MessageKind.Connection) Message = null;

            // Automations veranderen zelden: niet bij elke poll opnieuw ophalen, en een fout hier mag de rest niet storen.
            try
            {
                await RefreshAutomationsAsync(roomsTask.Result.Concat(zonesTask.Result).ToList(),
                    devicesTask.Result, lightsTask.Result, scenes);
            }
            catch
            {
                // Bij de volgende ronde opnieuw proberen.
            }
        }
        catch (Exception ex)
        {
            if (throwOnError) throw;
            SetMessage(Loc.T("no_connection", ex.Message), MessageKind.Connection);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void Sync(ObservableCollection<RoomViewModel> target, List<HueGroup> groups,
        Dictionary<string, HueDevice> devices, Dictionary<string, HueLight> lights,
        Dictionary<string, HueGroupedLight> grouped, List<HueScene> scenes)
    {
        foreach (RoomViewModel old in target.Where(r => groups.All(g => g.Id != r.Id)).ToList())
            target.Remove(old);

        foreach (HueGroup group in groups.OrderBy(g => g.Metadata?.Name))
        {
            RoomViewModel? vm = target.FirstOrDefault(r => r.Id == group.Id);
            if (vm == null)
            {
                vm = new RoomViewModel(_client!, group);
                target.Add(vm);
            }
            else
            {
                vm.UpdateGroup(group);
            }

            vm.SyncLights(LightsOf(group, devices, lights));
            vm.SyncScenes(scenes.Where(s => s.Group?.Rid == group.Id));
            vm.UpdateState(vm.GroupedLightId != null && grouped.TryGetValue(vm.GroupedLightId, out HueGroupedLight? g) ? g : null);
        }
    }

    private async Task RefreshAutomationsAsync(List<HueGroup> groups, List<HueDevice> devices, List<HueLight> lights, List<HueScene> scenes)
    {
        if (_client == null) return;
        if (!_automationsStale && (DateTime.Now - _lastAutomationsFetch).TotalSeconds < 15) return;

        Task<List<HueBehaviorInstance>?> instancesTask = _client.TryGetBehaviorInstancesAsync();
        Task<List<HueSmartScene>?> smartTask = _client.TryGetSmartScenesAsync();
        await Task.WhenAll(instancesTask, smartTask);
        List<HueBehaviorInstance>? instances = instancesTask.Result;
        List<HueSmartScene>? smartScenes = smartTask.Result;
        if (instances == null && smartScenes == null) return; // niets gelukt: oude lijst laten staan

        // De namen van de scripts veranderen niet; één keer ophalen is genoeg.
        if (instances != null && (_scriptNames == null || instances.Any(i => !_scriptNames.ContainsKey(i.ScriptId))))
        {
            List<HueBehaviorScript>? scripts = await _client.TryGetBehaviorScriptsAsync();
            if (scripts != null)
                _scriptNames = scripts.Where(s => s.Metadata?.Name != null).ToDictionary(s => s.Id, s => s.Metadata!.Name, StringComparer.OrdinalIgnoreCase);
        }

        _lastAutomationsFetch = DateTime.Now;
        _automationsStale = false;

        Dictionary<string, HashSet<string>> owners = BuildOwnerMap(groups, devices, lights, scenes);
        Dictionary<string, string> groupNames = groups.ToDictionary(g => g.Id, g => g.Metadata?.Name ?? Loc.T("default_room"));

        var current = new List<AutomationViewModel>();

        foreach (HueBehaviorInstance instance in instances ?? new List<HueBehaviorInstance>())
        {
            HashSet<string> roomIds = ResolveRooms(AutomationText.CollectRefs(instance.Configuration), owners);
            if (roomIds.Count == 0 && instance.Dependees != null)
                roomIds = ResolveRooms(AutomationText.CollectRefs(instance.Dependees), owners);

            AutomationViewModel vm = GetAutomationVm(instance.Id, isSmartScene: false);
            string? scriptName = _scriptNames != null && _scriptNames.TryGetValue(instance.ScriptId, out string? sn) ? sn : null;
            vm.Update(instance, scriptName, roomIds, RoomNamesText(roomIds, groupNames));
            current.Add(vm);
        }

        foreach (HueSmartScene smart in smartScenes ?? new List<HueSmartScene>())
        {
            var roomIds = new HashSet<string>();
            if (smart.Group != null && groupNames.ContainsKey(smart.Group.Rid)) roomIds.Add(smart.Group.Rid);

            AutomationViewModel vm = GetAutomationVm(smart.Id, isSmartScene: true);
            vm.Update(smart, roomIds, RoomNamesText(roomIds, groupNames));
            current.Add(vm);
        }

        // Verdwenen automations opruimen; alleen weglaten als de bijbehorende lijst echt opgehaald is.
        foreach (string gone in _automationVms.Where(kv => !current.Contains(kv.Value) &&
                     (kv.Value.IsSmartScene ? smartScenes != null : instances != null)).Select(kv => kv.Key).ToList())
            _automationVms.Remove(gone);
        List<AutomationViewModel> all = _automationVms.Values
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        AutomationViewModel.SyncOrdered(Automations, all);
        foreach (RoomViewModel room in Rooms.Concat(Zones))
            room.SyncAutomations(all.Where(a => a.RoomIds.Contains(room.Id)).ToList());
    }

    private AutomationViewModel GetAutomationVm(string id, bool isSmartScene)
    {
        if (!_automationVms.TryGetValue(id, out AutomationViewModel? vm))
        {
            vm = new AutomationViewModel(_client!, id, isSmartScene);
            _automationVms[id] = vm;
        }
        return vm;
    }

    /// <summary>
    /// Koppelt elk resource-id (device, lamp, grouped_light, scene, ...) aan de room(s) of zone(s) waar het bij hoort,
    /// zodat een automation die naar een lamp of scene verwijst toch bij de juiste room terechtkomt.
    /// </summary>
    private static Dictionary<string, HashSet<string>> BuildOwnerMap(List<HueGroup> groups, List<HueDevice> devices,
        List<HueLight> lights, List<HueScene> scenes)
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        void Add(string rid, string groupId)
        {
            if (!map.TryGetValue(rid, out HashSet<string>? set)) map[rid] = set = new HashSet<string>();
            set.Add(groupId);
        }

        Dictionary<string, HueDevice> deviceById = devices.ToDictionary(d => d.Id);
        foreach (HueGroup group in groups)
        {
            Add(group.Id, group.Id);
            foreach (ResourceRef service in group.Services) Add(service.Rid, group.Id);
            foreach (ResourceRef child in group.Children)
            {
                Add(child.Rid, group.Id);
                if (child.Rtype == "device" && deviceById.TryGetValue(child.Rid, out HueDevice? device))
                    foreach (ResourceRef service in device.Services) Add(service.Rid, group.Id);
            }
        }
        foreach (HueScene scene in scenes)
            if (scene.Group != null && map.ContainsKey(scene.Group.Rid))
                foreach (string groupId in map[scene.Group.Rid].ToList()) Add(scene.Id, groupId);
        return map;
    }

    private static HashSet<string> ResolveRooms(IEnumerable<(string Rid, string Rtype)> refs, Dictionary<string, HashSet<string>> owners)
    {
        var result = new HashSet<string>();
        foreach ((string rid, _) in refs)
            if (owners.TryGetValue(rid, out HashSet<string>? groupIds))
                result.UnionWith(groupIds);
        return result;
    }

    private static string RoomNamesText(HashSet<string> roomIds, Dictionary<string, string> groupNames) =>
        string.Join(", ", roomIds.Where(groupNames.ContainsKey).Select(id => groupNames[id]).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase));

    /// <summary>Rooms bevatten devices (met een light-service), zones bevatten rechtstreeks lights.</summary>
    private static IEnumerable<HueLight> LightsOf(HueGroup group, Dictionary<string, HueDevice> devices, Dictionary<string, HueLight> lights)
    {
        foreach (ResourceRef child in group.Children)
        {
            if (child.Rtype == "light" && lights.TryGetValue(child.Rid, out HueLight? direct))
            {
                yield return direct;
            }
            else if (child.Rtype == "device" && devices.TryGetValue(child.Rid, out HueDevice? device))
            {
                foreach (ResourceRef service in device.Services.Where(s => s.Rtype == "light"))
                    if (lights.TryGetValue(service.Rid, out HueLight? light))
                        yield return light;
            }
        }
    }

    // ===== Koppelen =====

    /// <summary>Zoekt bridges in je netwerk. Vindt het er precies één, dan begint het meteen met koppelen.</summary>
    private async Task DiscoverAsync()
    {
        StopPairing();
        FoundBridges.Clear();
        IsSearching = true;
        PairStatus = Loc.T("pair_searching");
        List<DiscoveredBridge> found;
        try
        {
            found = await HueClient.DiscoverAsync();
        }
        catch
        {
            found = new List<DiscoveredBridge>();
        }
        finally
        {
            IsSearching = false;
        }

        foreach (string ip in found.Select(b => b.Ip).Where(ip => !string.IsNullOrWhiteSpace(ip)).Distinct())
            FoundBridges.Add(ip);

        if (FoundBridges.Count == 1)
        {
            PairIp = FoundBridges[0];
            await PairAsync();
        }
        else if (FoundBridges.Count > 1)
        {
            PairStatus = Loc.T("pair_multiple");
        }
        else
        {
            PairStatus = Loc.T("pair_none");
        }
    }

    /// <summary>Wacht tot iemand op de knop van de bridge drukt (maximaal een minuut) en koppelt dan.</summary>
    private async Task PairAsync()
    {
        string ip = PairIp.Trim();
        if (ip.Length == 0) return;

        StopPairing();
        var cts = new CancellationTokenSource();
        _pairCts = cts;
        IsPairing = true;
        DateTime end = DateTime.Now.AddSeconds(PairSeconds);
        try
        {
            while (!cts.IsCancellationRequested)
            {
                PairSecondsLeft = Math.Max(0, (int)Math.Ceiling((end - DateTime.Now).TotalSeconds));
                if (PairSecondsLeft == 0)
                {
                    PairStatus = Loc.T("pair_timeout");
                    return;
                }
                PairStatus = Loc.T("pair_press", ip);

                string? key;
                try
                {
                    key = await HueClient.PairAsync(ip);
                }
                catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException)
                {
                    PairStatus = Loc.T("pair_unreachable", ip);
                    return;
                }
                catch (HueException ex)
                {
                    PairStatus = Loc.T("pair_failed", ex.Message);
                    return;
                }

                if (cts.IsCancellationRequested) return;
                if (key != null)
                {
                    PairStatus = Loc.T("paired");
                    var config = new BridgeConfig { Ip = ip, ApiKey = key, Name = "Hue Bridge" };
                    config.Save();
                    IsPairing = false;
                    await ConnectAsync(config);
                    return;
                }

                try { await Task.Delay(1000, cts.Token); }
                catch (TaskCanceledException) { return; }
            }
        }
        finally
        {
            if (_pairCts == cts)
            {
                IsPairing = false;
                _pairCts = null;
            }
        }
    }

    private void StopPairing()
    {
        _pairCts?.Cancel();
        _pairCts = null;
        IsPairing = false;
    }

    public void ShowMessage(string text) => Message = text;

    // ===== Navigatie (ook met de terug/verder-knoppen van de muis) =====

    private (Screen Screen, RoomViewModel? Room)? _forward;

    private void GoHome()
    {
        CancelRecording();
        if (Screen is Screen.Room or Screen.Settings) _forward = (Screen, CurrentRoom);
        SelectedLight = null;
        IsLibraryOpen = false;
        CurrentRoom = null;
        Screen = Screen.Home;
    }

    /// <summary>Terug: eerst een open paneel sluiten, anders naar het vorige scherm.</summary>
    public void GoBack()
    {
        if (_recording != null) { CancelRecording(); return; }
        if (SelectedLight != null) { SelectedLight = null; return; }
        if (IsLibraryOpen) { IsLibraryOpen = false; return; }
        if (Screen is Screen.Room or Screen.Settings) GoHome();
        else if (Screen == Screen.Pairing && HasBridge) CancelPairCommand.Execute(null);
    }

    /// <summary>Verder: terug naar het scherm dat je net met "terug" verliet.</summary>
    public void GoForward()
    {
        if (Screen != Screen.Home || _forward == null) return;
        (Screen screen, RoomViewModel? room) = _forward.Value;
        _forward = null;
        if (screen == Screen.Room && room != null && (Rooms.Contains(room) || Zones.Contains(room)))
        {
            CurrentRoom = room;
            Screen = Screen.Room;
        }
        else if (screen == Screen.Settings)
        {
            OpenSettingsCommand.Execute(null);
        }
    }

    // ===== Sneltoetsen instellen =====

    private void StartRecording(HotKeySettingViewModel item)
    {
        CancelRecording();
        App.SuspendHotKeys(); // anders vangt de oude sneltoets je toetsen op
        _recording = item;
        item.IsRecording = true;
    }

    private void CancelRecording()
    {
        if (_recording == null) return;
        _recording.IsRecording = false;
        _recording = null;
        ApplyHotKeys();
    }

    /// <summary>Toetsaanslag uit het venster. True = opgevangen (niet verder doorgeven).</summary>
    public bool HandleKey(ModifierKeys modifiers, Key key)
    {
        if (_recording == null) return false;
        if (key == Key.Escape && modifiers == ModifierKeys.None)
        {
            CancelRecording();
            return true;
        }
        if (HotKeys.IsModifierKey(key)) return true; // wachten op de echte toets
        if (!HotKeys.IsValid(modifiers, key))
        {
            SetMessage(Loc.T("hk_need_modifier"), MessageKind.HotKey);
            return true;
        }

        string text = HotKeys.Format(modifiers, key);
        HotKeySettingViewModel item = _recording;
        // Dezelfde combinatie kan maar één ding doen.
        foreach (HotKeySettingViewModel other in HotKeySettings.Where(h => h != item && h.Value == text))
            other.Value = "";
        item.Value = text;
        item.IsRecording = false;
        _recording = null;
        SaveHotKey();
        return true;
    }

    private void SaveHotKey()
    {
        App.Settings.Save();
        ApplyHotKeys();
    }

    private void ApplyHotKeys()
    {
        string? error = App.ApplyHotKeys();
        if (error != null) SetMessage(error, MessageKind.HotKey);
        else if (_messageKind == MessageKind.HotKey) Message = null;
    }

    private static void SetLanguage(string code)
    {
        if (code == Loc.Instance.Language) return;
        App.Settings.Language = code;
        App.Settings.Save();
        Loc.Instance.SetLanguage(code);
    }

    /// <summary>Teksten die in code opgebouwd worden opnieuw laten lezen na het wisselen van taal.</summary>
    private void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(PairTitle));
        OnPropertyChanged(nameof(PairWaitingText));
        OnPropertyChanged(nameof(VersionText));
        RaiseSummary();
        foreach (RoomViewModel room in Rooms.Concat(Zones)) room.RaiseTexts();
        foreach (AutomationViewModel automation in _automationVms.Values) automation.RaiseTexts();
        foreach (SceneTemplateViewModel t in WhiteTemplates.Concat(ColorTemplates)) t.RaiseName();
        foreach (HotKeySettingViewModel h in HotKeySettings) h.RaiseTexts();
        foreach (LanguageItemViewModel l in Languages) l.Raise();
    }

    private void RaiseSummary()
    {
        OnPropertyChanged(nameof(LightsOnSummary));
        OnPropertyChanged(nameof(AnyOn));
    }

    /// <summary>Maakt de scene aan op de bridge, zet ze meteen aan en sluit de bibliotheek.</summary>
    private async Task CreateSceneAsync(string defaultName, JsonArray actions)
    {
        if (_client == null || CurrentRoom == null || Busy) return;
        if (CurrentRoom.Lights.Count == 0)
        {
            Message = Loc.T("room_no_lights");
            return;
        }

        RoomViewModel room = CurrentRoom;
        string name = UniqueName(room, string.IsNullOrWhiteSpace(NewSceneName) ? defaultName : NewSceneName.Trim());
        Busy = true;
        try
        {
            string? id = await _client.CreateSceneAsync(name, room.Id, room.IsZone, actions);
            if (id != null) await _client.RecallSceneAsync(id);
            IsLibraryOpen = false;
            await RefreshAsync();
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>De bridge weigert twee scenes met dezelfde naam in één room.</summary>
    private static string UniqueName(RoomViewModel room, string name)
    {
        if (name.Length > 28) name = name[..28];
        string candidate = name;
        for (int i = 2; room.Scenes.Any(s => string.Equals(s.Name, candidate, StringComparison.OrdinalIgnoreCase)); i++)
            candidate = $"{name} {i}";
        return candidate;
    }
}

/// <summary>Sjabloon in de bibliotheek, met een voorbeeldverloop.</summary>
public class SceneTemplateViewModel : ObservableObject
{
    public void RaiseName() => OnPropertyChanged(nameof(Name));

    public SceneTemplate Template { get; }
    public string Name => Loc.T(Template.Key);
    public Brush PreviewBrush { get; }

    public SceneTemplateViewModel(SceneTemplate template)
    {
        Template = template;
        List<Color> colors = template.IsWhite
            ? new List<Color> { ToColor(ColorMath.MirekToRgb(template.Mirek ?? 366)) }
            : template.PaletteRgb.Select(ToColor).ToList();
        if (template.IsWhite)
        {
            // Wit: lichte variant naar het eigen tintje, donkerder bij lage helderheid.
            double f = 0.35 + 0.65 * template.Brightness / 100.0;
            Color c = colors[0];
            colors = new List<Color> { c, Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f)) };
        }
        if (colors.Count == 1) colors.Add(colors[0]);

        var stops = new GradientStopCollection();
        for (int i = 0; i < colors.Count; i++) stops.Add(new GradientStop(colors[i], i / (double)(colors.Count - 1)));
        var brush = new LinearGradientBrush(stops, 0);
        brush.Freeze();
        PreviewBrush = brush;
    }

    private static Color ToColor(ColorMath.Rgb c) => Color.FromRgb(c.R, c.G, c.B);
}

/// <summary>Eén instelbare sneltoets in het instellingenscherm.</summary>
public class HotKeySettingViewModel : ObservableObject
{
    private readonly Func<string> _get;
    private readonly Action<string> _set;

    private readonly string _labelKey;
    public string Label => Loc.T(_labelKey);

    public string Value
    {
        get => _get();
        set
        {
            _set(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(Display));
        }
    }

    public string Display => IsRecording ? Loc.T("hk_press") : string.IsNullOrWhiteSpace(Value) ? Loc.T("hk_off") : Value;

    public void RaiseTexts()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Display));
    }

    private bool _isRecording;
    public bool IsRecording
    {
        get => _isRecording;
        set
        {
            if (SetProperty(ref _isRecording, value)) OnPropertyChanged(nameof(Display));
        }
    }

    public ICommand RecordCommand { get; }
    public ICommand ClearCommand { get; }

    public HotKeySettingViewModel(string labelKey, Func<string> get, Action<string> set,
        Action<HotKeySettingViewModel> startRecording, Action save)
    {
        _labelKey = labelKey;
        _get = get;
        _set = set;
        RecordCommand = new RelayCommand(() => startRecording(this));
        ClearCommand = new RelayCommand(() =>
        {
            Value = "";
            save();
        });
    }
}

/// <summary>Eén taal in de taalkeuze.</summary>
public class LanguageItemViewModel : ObservableObject
{
    public string Code { get; }
    public string Name { get; }
    public bool IsSelected => Loc.Instance.Language == Code;
    public ICommand SelectCommand { get; }

    public LanguageItemViewModel(LanguageOption option, Action<string> select)
    {
        Code = option.Code;
        Name = option.Name;
        SelectCommand = new RelayCommand(() => select(Code));
    }

    public void Raise() => OnPropertyChanged(nameof(IsSelected));
}
