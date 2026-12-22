<div align="center">

<img src="assets/Glasshouse.png" alt="Glasshouse Icon" width="96" />

# Glasshouse

**Lightweight, offline, adaptive glass desktop widgets for Windows 11.**

Keep a countdown and your current track on the desktop. Both widgets run in one Windows app and share the same wallpaper cache, glass renderer and settings.

<p>
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2011%20x64-0078D6?style=flat-square&logo=windows11&logoColor=white" />
  <a href="LICENSE.md"><img alt="License" src="https://img.shields.io/badge/license-MIT-blue?style=flat-square" /></a>
</p>

<p>
  <a href="https://github.com/rishi-t-99/glasshouse/releases/latest">
    <img alt="Download the latest release" src="https://img.shields.io/badge/Download-Latest%20release-0078D6?style=for-the-badge&logo=github" />
  </a>
</p>

[Music](#music) · [Features](#features) · [Screenshots](#screenshots) · [Build & Run](#build-and-run) · [Usage](#usage) · [Testing](#testing)

</div>

---

## Status

> **Work in progress** — Glasshouse is actively being developed, though updates may be a bit slow right now while I'm in the middle of exams. Planned additions include a **clock**, **local music playback**, and a **search bar** to replace Windows Search.

---

## Music

Turn on **Music** from the Glasshouse tray menu or choose **Settings → Behaviour → Music → Apply**. It starts off. The card follows the current Windows media session, including Spotify desktop and browsers that publish media controls. Glasshouse needs no account or network connection.

- Hover or focus the card to reveal transport controls. Click the progress bar to seek. Players decide which commands and timeline information are available.
- Press Space to play or pause, use Left and Right for previous and next, or use Tab and Enter to select a button.
- Drag the artwork or text to move the card. Hold Shift to bypass snapping. Right-click for settings or to hide Music.
- Appearance, scale, frame rate, reduced motion and window behaviour apply to both cards. Music saves only its visibility and position in `music-v1.txt` alongside the existing profile. Album art stays in memory.

With no active session the card shows **Nothing playing**. If a player does not publish a session, Glasshouse cannot display or control it. This stage does not play files or connect to the Spotify Web API.

## Features

- **Adaptive Glass Engine** — Dynamically samples and responds to your desktop wallpaper with configurable **Auto / Light / Dark** appearance, tint, and blur sliders.
- **Exact & Approximate Countdowns** — Switch between live `DAYS / HOURS / MINUTES / SECONDS` and approximate day views (`~947 days`) with a single click.
- **Multi-Event Paging** — Hover to add a new countdown or cycle smoothly between saved events with animated pagination dots.
- **Customizable Controls** — Right-click anywhere on the widget to tune appearance, widget scale (`Small` / `Medium` / `Large`, `75%–150%`), motion, and window behaviour.
- **Offline & Ultra-Lightweight** — Embeds the icon, `Inter` font, and rendering engine into a single executable. No cloud sync, no Electron/CEF bloat, and no package restore required.

## Screenshots

<p align="center">
  <img src="assets/screenshots/prev.gif" alt="Sliding digit animation and adaptive glass preview" width="420" />
</p>

<details>
<summary>More screenshots (Desktop, Light/Dark modes, Settings)</summary>

<p align="center">
  <img src="assets/screenshots/desktop.jpg" alt="Glasshouse desktop widget in Light Mode" width="100%" />
</p>

| Approximate (Light) | Approximate (Dark) | Settings |
| :---: | :---: | :---: |
| <img src="assets/screenshots/light.png" alt="Approximate countdown light mode" width="240" /> | <img src="assets/screenshots/dark.png" alt="Approximate countdown dark mode" width="240" /> | <img src="assets/screenshots/settings.jpg" alt="Glasshouse Settings panel" width="240" /> |

</details>

---

## Build and Run

Build this branch to try Music. The latest published release may contain only the countdown.

### Requirements
- **Windows 11 (x64)**
- **64-bit PowerShell** (see `requirements.txt` for the native Windows components used)

### From Source

Open PowerShell in the repository root and run:

```powershell
.\build.ps1
.\Glasshouse.exe
```

The build script compiles and embeds the app icon, `Inter` font, and `Glasshouse.Rendering` engine into a single standalone `Glasshouse.exe`. No package restore or third-party SDK install is needed.

---

## Usage

| Action | Result |
| :--- | :--- |
| **Left-click** | Toggle between exact time and approximate days |
| **Hover** | Reveal controls to add a countdown or navigate between events |
| **Right-click** | Open Settings (glass tint/blur, size, motion, and window behaviour) |

For full details on settings, local data locations, and diagnostics, see [`docs/guide.md`](docs/guide.md).

---

## Testing

To run offscreen verification checks using generated events and backgrounds:

```powershell
.\Examples\verify.ps1
```

---

The offscreen suite includes Small, Medium and Large at light, dark and automatic settings on two backgrounds with bright and dark covers. It also checks missing art, seek bounds, rapid reversals and reduced motion.

Run `./Examples/verify.ps1 -MusicBenchmark` in an interactive Windows session to open a sample live countdown and a simulated media session in one test process. Keep the pointer off both widgets. The console reports CPU as a percentage of one core, private MiB and Music presentation rate for playing, paused and repeated skips. This measures the rendering path with synthetic events. Check real player integration separately by switching between a browser and Spotify desktop, pausing, seeking and closing both.

## Credits & License

- AI assisted with the Music widget, tests and documentation.
- Music uses the Windows media session API and .NET Framework components included with Windows 11. The transport buttons and missing-art symbol are drawn in code. No icon pack or additional library is bundled.

- **License:** Released under the [MIT License](LICENSE.md).
- **Typography:** [Inter](https://rsms.me/inter/) is bundled under the [SIL Open Font License](Engine/Fonts/OFL.txt).
- **Author:** [rishi-t-99](https://github.com/rishi-t-99)
