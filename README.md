# HueDesk

A fast, local Windows app to control your Philips Hue lights, styled after the official Hue app.
No account, no cloud: HueDesk talks directly to the Hue Bridge on your own network.

<!-- Add a screenshot here, e.g. docs/screenshot.png -->
<!-- ![HueDesk](docs/screenshot.png) -->

## Download

1. Go to [**Releases**](../../releases/latest) and download `HueDesk.exe`.
2. Double-click it. HueDesk offers to install itself: it goes into the Start menu, with an optional desktop
   shortcut. No administrator rights needed, and .NET is included in the file.
   Prefer a portable app? Click **Just run it**.
3. Follow the steps on screen to connect your Hue Bridge (see [First start](#first-start)).

**Updating:** download the new exe and double-click it. HueDesk closes the old version and offers to replace it;
your settings and bridge connection are kept.
**Uninstalling:** Windows Settings → Apps → HueDesk → Uninstall.

Windows may show **"Windows protected your PC"** the first time, because the app isn't signed with a
paid certificate. Click **More info → Run anyway**. You only need to do this once.

## Why?

Philips has no regular control app for Windows; Hue Sync only makes your lights follow your screen.
HueDesk fills that gap: control your lights from your PC without picking up your phone, often without
even opening a window.

## Features

**Rooms and lights**
- Rooms and zones as tiles with icons, coloured like the lights that are on
- Turn rooms on/off and dim them straight from the home screen
- Per light: on/off, brightness, colour wheel and white tones (warm to cool)
- Multi-colour (gradient) lights such as the Play floor lamp, Signe and lightstrips: set each colour point,
  add or remove points, or give the whole light one colour

**Scenes**
- Recall a room's scenes with one click; the active scene is highlighted
- Built-in library with 6 white presets and 10 colour palettes to create new scenes
- Save the current lighting as a scene
- Delete scenes with a right-click
- New scenes also show up in the official Hue app

**Automations**
- **Automations** tab on the home screen with every automation from the Hue app (wake up, go to sleep, timers,
  scene schedules, ...), including the time, days and room(s)
- Each room also lists its own automations
- Turn automations on or off, or delete them
- Click an automation that runs at fixed times to edit its name, lights, start/end time and days
- Add an automation that turns on a scene in a room or zone at fixed times and days, for the whole room or only
  some of its lights (**+ Add**)
- Changes show up in the official Hue app; other automation types (wake up, sensors, ...) are still created there

**Windows integration**
- Tray icon (next to the clock) with a quick panel: all rooms on/off and dimming, plus "All off"
- Global hotkeys (configurable): by default `Ctrl+Alt+H` for the quick panel and `Ctrl+Alt+U` for all lights off
- Start with Windows (tray icon only, no window)
- Closing the window keeps HueDesk running in the tray (configurable)
- Available in English (default), Dutch, French and German; switch live in Settings
- Back/forward with your mouse side buttons or `Alt+←` / `Alt+→`
- Dark theme, single instance

## First start

HueDesk guides you through connecting your bridge:

1. Make sure your PC and your Hue Bridge are on the same network (same router or Wi-Fi).
2. HueDesk searches for your bridge automatically. If it finds more than one, pick yours.
   If it finds none, enter the bridge's IP address (shown in the Hue app under your bridge's settings).
3. Press the big round button on top of the bridge. HueDesk connects by itself; you have one minute.

Already using [WinHue](https://github.com/Hyrules/WinHue)? HueDesk picks up that connection automatically.
You can reconnect later via **Settings → Bridge**.

## Usage

| What | How |
| --- | --- |
| Quick panel | Left-click the tray icon, or `Ctrl+Alt+H` |
| All lights off | **All off** button, tray icon menu, or `Ctrl+Alt+U` |
| Colour of a light | Open a room and click a light |
| Add a scene | In a room: **+ Add** next to "Scenes" |
| Delete a scene | Right-click the scene |
| All automations | **Automations** tab on the home screen |
| Add an automation | **+ Add** on the Automations tab, or next to "Automations" in a room |
| Edit an automation | Click it |
| Turn an automation on/off or delete it | The switch and **Delete** button on its row |
| Back / forward | Mouse side buttons, or `Alt+←` / `Alt+→` |
| Settings | Gear icon top right, or right-click the tray icon |
| Quit | Right-click the tray icon → **Quit** |

## Requirements

- Windows 10 or 11 (64-bit)
- A Philips Hue Bridge v2 (the square one) on the same network as your PC

## Building from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), e.g. through Visual Studio 2022
with the ".NET desktop development" workload.

```powershell
git clone https://github.com/DeBubbles/HueDesk.git
cd HueDesk
dotnet run --project HueDesk
```

In Visual Studio: open `HueDesk.sln` and press F5.

To build a single self-contained exe, run `.\publish.ps1`. The result is `publish\HueDesk.exe`.

### Releases

The GitHub Actions workflow in `.github/workflows/release.yml` builds the exe and attaches it to a release
whenever you push a version tag. Set `<Version>` in `HueDesk/HueDesk.csproj` to the new number, commit, and then:

```powershell
git push origin master
git tag v0.6.0
git push origin v0.6.0
```

## Where is data stored?

Everything stays on your PC, in `%APPDATA%\HueDesk\`:

- `bridge.json`: IP address and key of your bridge
- `settings.json`: settings and hotkeys

*Start with Windows* uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
Nothing is sent to the internet, except a lookup at `discovery.meethue.com` to find your bridge while connecting.

## How it works

HueDesk uses the bridge's local [Hue API v2 (CLIP v2)](https://developers.meethue.com/develop/hue-api-v2/).
It reads the state every 3 seconds and sends changes immediately; sliders send at most one command every 250 ms
so the bridge isn't flooded.

Built with C#, .NET 8 and WPF, without any external NuGet packages.

```
HueDesk/
├── Hue/          Hue API client, models, colour conversion (RGB ↔ xy, mirek), icons, scene library, settings
├── ViewModels/   Logic per screen: home, room, light (incl. gradient), scenes, automations (MVVM)
├── Services/     Tray icon, global hotkeys, start with Windows
├── Controls/     Colour wheel, white bar, line icons, converters
├── Themes/       Dark theme
├── MainWindow    Main window
└── QuickWindow   Quick panel next to the clock
```

## Limitations

- Windows only, one bridge at a time
- Only automations that run at fixed times can be edited, and only "scene at fixed times" automations can be
  created; sensors and switches are not supported
- No dynamic scenes and no screen or music sync
- Existing scenes can be recalled and deleted, but not edited yet

## Roadmap

- [x] Tray icon, quick panel, All off, hotkeys, start with Windows
- [x] Guided bridge setup on first start
- [x] English, Dutch, French and German interface
- [x] Automations: view, switch on/off, add, edit and delete
- [ ] More automation types (wake up, sunrise/sunset)
- [ ] Instant updates via the bridge's EventStream instead of polling every 3 seconds
- [ ] Automatic reconnect and a clear connection status
- [ ] Favourite scenes on the home screen
- [ ] Edit scenes and reorder rooms and lights
- [ ] Compact mode
- [ ] Multiple bridges

Ideas or bugs? Feel free to open an issue.

## Disclaimer

HueDesk is an independent hobby project and is not affiliated with or endorsed by Philips or Signify.
Philips Hue is a trademark of Signify. The icons and scene library are original designs.
