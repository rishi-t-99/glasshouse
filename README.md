<div align="center">

<img src="assets/Glasshouse.png" alt="Glasshouse icon" width="96" />

# Glasshouse

**Lightweight, adaptive glass desktop widgets for Windows 11.**

Glasshouse widgets pick up the wallpaper behind them and adapt their tint, blur and contrast to match. It includes countdown, music and clock widgets, live weather and a search bar, all built on one shared glass engine and shipped as a single small executable.

<p>
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2011%20x64-0078D6?style=flat-square&logo=windows11&logoColor=white" />
  <img alt="Language" src="https://img.shields.io/github/languages/top/rishi-t-99/glasshouse?style=flat-square" />
  <img alt="Download size" src="https://img.shields.io/badge/size-~0.7%20MB-blueviolet?style=flat-square" />
  <img alt="Dependencies" src="https://img.shields.io/badge/dependencies-none-lightgrey?style=flat-square" />
  <a href="LICENSE.md"><img alt="License" src="https://img.shields.io/badge/license-MIT-blue?style=flat-square" /></a>
</p>

<p>
  <a href="https://github.com/rishi-t-99/glasshouse/releases/latest">
    <img alt="Download Glasshouse.exe" src="https://img.shields.io/badge/Download-Glasshouse.exe-0078D6?style=for-the-badge&logo=github" />
  </a>
</p>

[Widgets](#widgets) · [Screenshots](#screenshots) · [Build and run](#build-and-run) · [Usage](#usage) · [Privacy](#privacy) · [Known limitations](#known-limitations)

</div>

---

## Status

> **Early version.** Glasshouse works day to day and is still being improved, though updates may be slow while I'm busy with exams. See [what's new in each release](https://github.com/rishi-t-99/glasshouse/releases).

---

## Widgets

### Countdown
- Multiple countdowns with exact or approximate dates (`~947 days`).
- Day view and live view (`DAYS / HOURS / MINUTES / SECONDS`) with rolling digits.
- Hover to add a countdown or move between events, with animated pagination dots.
- Optional **Auto cycle** moves through your events when you leave the widget alone. Choose the delay and interval from its menu. Off by default.

### Music
- Shows and controls what's playing through Windows media controls, including Spotify, browsers and other apps that report to Windows.
- Album art, progress bar, previous, play/pause and next, with the accent colour taken from the cover.
- Several players at once: each gets its own page, and the widget slides to whichever started playing (or stay manual).
- A small monochrome icon shows the source app, and its name appears when you hover the icon.
- Long titles scroll automatically.
- Optional record label lookup, off by default (see [Privacy](#privacy)). The footer can alternate between the album and the label.
- A quiet "Nothing playing" state, with an optional setting to hide the widget when idle.

### Clock
- Digital time and date beside a choice of faces: Classic, Numbers, Roman, Dots, Rings or Minimal, or none.
- 12 or 24-hour time, following Windows until you choose. Seconds are optional, with rolling digits like Countdown.
- Current temperature in the top right corner, with an icon for sun, moon, cloud, fog, drizzle, rain, snow or thunder. It uses your Windows location or a city you choose, in Celsius or Fahrenheit. Turn it off with **Show weather**.
- Wakes once a minute, or once a second when seconds are shown. Weather is checked every 20 minutes.

### Accent colour
- One accent for the clock, menus, Settings, search bar, widget manager and countdown editor. It comes from your wallpaper, or choose your own under **Settings → Appearance**. It is lightened or darkened as needed to stay readable on the glass.
- Countdown events follow it unless you gave them another colour. Music keeps the colours of the album cover.

### Widget manager
- Choose **Manage widgets...** from any right-click menu or the tray icon.
- Show or hide each widget, see what it is doing and reset its position.
- Widgets form out of a small drop of glass when you show them and melt away when you hide them. Set the speed under **Settings → Motion**. **Reduce motion** turns this off.
- **Find** lifts a widget above other windows for a moment and draws a ring around it.

### Search bar
- Press **Alt+Space** anywhere to find apps, files and folders by name. Off by default. Turn it on in the widget manager or the tray menu.
- **Enter** opens the result, **Ctrl+Enter** shows it in its folder and **Esc** closes the bar.
- Drag it anywhere on the screen. It remembers the spot.
- Forgives small typing mistakes and learns what you open.
- Works out sums such as `45*12`, and can show or hide widgets.
- Uses its own list of file names instead of Windows Search. It covers your user folder, the rest of your built-in drives apart from Windows and installed programs, and any folders you add.
- Finds media by type too. Try `videos` or `goa photos`. Photos and videos show thumbnails.

### Shared engine
- **Adaptive glass:** samples your wallpaper and switches between light and dark glass automatically, or set Auto, Light or Dark yourself.
- **Glass effect:** widgets, menus and windows form from a drop of clear glass that bends the wallpaper behind it, and melt away when closed.
- **Settings:** glass tint and blur, size (Small, Medium, Large, or 75% to 150%), motion (match your display's refresh rate, or cap the frame rate), startup, position lock and window layering.
- **Snapping:** drag to snap to the top centre or screen corners. Hold Shift to bypass it.
- **Liquid pages:** changing event, song or Settings page sends a drop of glass across that bends the text beneath it. The marker behind the chosen tab lifts into glass and glides too.

## Performance

| Metric | Value |
| :--- | :--- |
| Download size | about 0.7 MB |
| Idle CPU | about 0% |
| RAM | roughly 30 to 50 MB in Task Manager on my PC |
| External dependencies | None on Windows 11 x64 |

Measured on one machine, so your numbers may differ.

---

## Screenshots

<p align="center">
  <img src="assets/screenshots/pages.gif" alt="A drop of glass gliding across the countdown widget to change events" width="451" />
</p>

<p align="center">
  <img src="assets/screenshots/clock.png" alt="Four of the clock faces: Classic, Rings, Roman and Dots" width="640" />
</p>

| Settings | Countdown (Light) | Countdown (Dark) |
| :---: | :---: | :---: |
| <img src="assets/screenshots/settings.png" alt="Glasshouse settings with the accent colour picker" width="280" /> | <img src="assets/screenshots/light.png" alt="Approximate countdown, light mode" width="240" /> | <img src="assets/screenshots/dark.png" alt="Approximate countdown, dark mode" width="240" /> |

---

## Build and run

### Requirements
- Windows 11 (x64)
- PowerShell

### From source

Open PowerShell in the repository root and run:

```powershell
.\build.ps1
.\Glasshouse.exe
```

The build script compiles the app and embeds the icon, the Inter font and the rendering engine into a single executable. No package restore or third party SDK is needed.

### Uninstall

Turn off **Start with Windows** in Settings, quit Glasshouse from the tray and delete `Glasshouse.exe`. To remove your countdowns and settings too, delete `%APPDATA%\Glasshouse`, or `%APPDATA%\Luma` if you upgraded from an early version.

---

## Usage

| Action | Result |
| :--- | :--- |
| **Left-click** (Countdown) | Toggle between exact time and approximate days |
| **Hover** | Reveal controls to add a countdown or move between pages |
| **Hover the source icon** (Music) | Show the name of the playing app |
| **Right-click** a widget | Open its menu. Switches and ticks apply at once and keep the menu open |
| **Click "Set city"** (Clock) | Choose a city when Windows does not share a location |
| **Alt+Space** | Open the search bar, once it is turned on |
| **Right-click** the tray icon | Show or hide widgets, open the widget manager or Settings |

For settings, data locations and diagnostics, see [`docs/guide.md`](docs/guide.md).

---

## Privacy

- No account and no telemetry. Only weather and record label lookup use the internet. Everything else works offline.
- **Weather** in the Clock widget is on by default. While the clock is showing it, your location, rounded to about 11 km, is sent to [Open-Meteo](https://open-meteo.com/) every 20 minutes. The location comes from Windows, if you allow it, or from a city you choose. City names you look up are sent there too. A chosen city is saved on this PC. Turn off **Show weather** and the clock sends nothing.
- **Record label** lookup in the Music widget is optional and off by default. When you turn it on, the album and artist of the playing track are sent to [MusicBrainz](https://musicbrainz.org/). Results are kept in memory only, and no listening history is saved to disk.
- Search keeps file names in memory and never reads file contents. What you open from the bar is remembered in `search-opened.txt` on this PC so it can rank higher. Clear it with **Forget what I opened** in the tray menu.

---

## Known limitations

- The glass samples your static wallpaper. It doesn't show windows or animated wallpapers behind it.
- Windows 11 x64 only. Windows 10 is untested.
- Search finds names, not text inside files. Hidden folders, `AppData` and `node_modules` are left out.
- Weather needs an internet connection, and either Windows location or a chosen city.
- The executable is unsigned, so Windows SmartScreen may warn on first run.
- Music source detection has been tested with Spotify. Other players (Chrome, Firefox, Edge, VLC, Apple Music) have so far been tested only in simulation.
- Multiple monitors have not been tested on real hardware.

---

## Testing

To run offscreen verification checks with generated events and backgrounds:

```powershell
.\Examples\verify.ps1
```

---

## Credits and license

- **License:** [MIT](LICENSE.md).
- **Typography:** [Inter](https://rsms.me/inter/), bundled under the [SIL Open Font License](Engine/Fonts/OFL.txt).
- **Icons:** source app icons come from [Simple Icons](https://simpleicons.org/) (CC0), and generic icons from [Lucide](https://lucide.dev/). The app icon was made with an online generator using Material Symbols (Apache 2.0). See `THIRD_PARTY_NOTICES` for the full list.
- **Weather:** data by [Open-Meteo.com](https://open-meteo.com/), under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- **Trademarks:** Spotify, Apple Music, YouTube, VLC and browser names and logos belong to their owners. Glasshouse is not affiliated with or endorsed by them.
- **Author:** [rishi-t-99](https://github.com/rishi-t-99)
