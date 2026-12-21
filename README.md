<div align="center">

<img src="assets/Glasshouse.png" alt="Glasshouse Icon" width="96" />

# Glasshouse

**Lightweight, offline, adaptive glass desktop widgets for Windows 11.**

The first widget is a countdown that automatically adapts its tint, blur, and contrast to the wallpaper behind it—compiled into a single native executable with zero external runtime dependencies.

<p>
  <img alt="Platform" src="[https://img.shields.io/badge/platform-Windows%2011%20x64-0078D6?style=flat-square&logo=windows11&logoColor=white](https://img.shields.io/badge/platform-Windows%2011%20x64-0078D6?style=flat-square&logo=windows11&logoColor=white)" />
  <img alt="Language" src="[https://img.shields.io/badge/C%23-99.4%25-239120?style=flat-square&logo=csharp&logoColor=white](https://img.shields.io/badge/C%23-99.4%25-239120?style=flat-square&logo=csharp&logoColor=white)" />
  <img alt="Download Size" src="[https://img.shields.io/badge/size-~1.14%20MB-blueviolet?style=flat-square](https://img.shields.io/badge/size-~1.14%20MB-blueviolet?style=flat-square)" />
  <img alt="RAM Usage" src="[https://img.shields.io/badge/RAM-~38--43%20MB-success?style=flat-square](https://img.shields.io/badge/RAM-~38--43%20MB-success?style=flat-square)" />
  <img alt="Dependencies" src="[https://img.shields.io/badge/dependencies-none-lightgrey?style=flat-square](https://img.shields.io/badge/dependencies-none-lightgrey?style=flat-square)" />
  <a href="LICENSE.md"><img alt="License" src="[https://img.shields.io/badge/license-MIT-blue?style=flat-square](https://img.shields.io/badge/license-MIT-blue?style=flat-square)" /></a>
</p>

<p>
  <a href="[https://github.com/rishi-t-99/glasshouse/releases/latest](https://github.com/rishi-t-99/glasshouse/releases/latest)">
    <img alt="Download Glasshouse.exe" src="[https://img.shields.io/badge/Download-Glasshouse.exe%20(1.14%20MB)-0078D6?style=for-the-badge&logo=github](https://img.shields.io/badge/Download-Glasshouse.exe%20(1.14%20MB)-0078D6?style=for-the-badge&logo=github)" />
  </a>
</p>

[Features](#features) · [Screenshots](#screenshots) · [Build & Run](#build-and-run) · [Usage](#usage) · [Testing](#testing)

</div>

---

## Status

> **Work in progress** — Glasshouse is actively being developed, though updates may be a bit slow right now while I'm in the middle of exams. Planned additions include a **clock**, a **music player**, and a **search bar** to replace Windows Search.

---

## Features

- **Adaptive Glass Engine** — Dynamically samples and responds to your desktop wallpaper with configurable **Auto / Light / Dark** appearance, tint, and blur sliders.
- **Exact & Approximate Countdowns** — Switch between live `DAYS / HOURS / MINUTES / SECONDS` and approximate day views (`~947 days`) with a single click.
- **Multi-Event Paging** — Hover to add a new countdown or cycle smoothly between saved events with animated pagination dots.
- **Customizable Controls** — Right-click anywhere on the widget to tune appearance, widget scale (`Small` / `Medium` / `Large`, `75%–150%`), motion, and window behaviour.
- **Offline & Ultra-Lightweight** — Embeds the icon, `Inter` font, and rendering engine into a single ~1.14 MB executable. No cloud sync, no Electron/CEF bloat, and no package restore required.

## Performance & Footprint

| Metric | Value |
| :--- | :--- |
| **Download size** | ~1.14 MB |
| **Installed size** | ~1.15 MB |
| **Estimated RAM usage** | 38–43 MB |
| **External dependencies** | None on Windows 11 x64 |

---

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

### Requirements
- **Windows 11 (x64)**
- **PowerShell** (see `requirements.txt` for the native Windows components used)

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

## Credits & License

- **License:** Released under the [MIT License](LICENSE.md).
- **Typography:** [Inter](https://rsms.me/inter/) is bundled under the [SIL Open Font License](Engine/Fonts/OFL.txt).
- **Author:** [rishi-t-99](https://github.com/rishi-t-99)
