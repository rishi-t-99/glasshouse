<a id="readme-top"></a>

<!-- PROJECT SHIELDS -->
[![Contributors][contributors-shield]][contributors-url]
[![Forks][forks-shield]][forks-url]
[![Stargazers][stars-shield]][stars-url]
[![Issues][issues-shield]][issues-url]
[![MIT License][license-shield]][license-url]
[![LinkedIn][linkedin-shield]][linkedin-url]

<!-- PROJECT LOGO -->
<br />
<div align="center">
  <a href="https://github.com/rishi-t-99/glasshouse">
    <img src="assets/Glasshouse.png" alt="Glasshouse icon" width="96" height="96">
  </a>

  <h1 align="center">Glasshouse</h1>

  <p align="center">
    Lightweight, adaptive glass desktop widgets for Windows 11.
    <br />
    <a href="docs/guide.md"><strong>Explore the docs »</strong></a>
    <br />
    <br />
    <a href="https://github.com/rishi-t-99/glasshouse/releases/latest">Download</a>
    &middot;
    <a href="https://github.com/rishi-t-99/glasshouse/issues/new?labels=bug">Report Bug</a>
    &middot;
    <a href="https://github.com/rishi-t-99/glasshouse/issues/new?labels=enhancement">Request Feature</a>
  </p>
</div>

<!-- TABLE OF CONTENTS -->
<details>
  <summary>Table of Contents</summary>
  <ol>
    <li>
      <a href="#about-the-project">About The Project</a>
      <ul>
        <li><a href="#built-with">Built With</a></li>
        <li><a href="#performance">Performance</a></li>
      </ul>
    </li>
    <li>
      <a href="#getting-started">Getting Started</a>
      <ul>
        <li><a href="#prerequisites">Prerequisites</a></li>
        <li><a href="#installation">Installation</a></li>
        <li><a href="#build-from-source">Build from source</a></li>
        <li><a href="#uninstall">Uninstall</a></li>
      </ul>
    </li>
    <li><a href="#usage">Usage</a></li>
    <li><a href="#features">Features</a></li>
    <li><a href="#privacy">Privacy</a></li>
    <li><a href="#known-limitations">Known Limitations</a></li>
    <li><a href="#roadmap">Roadmap</a></li>
    <li><a href="#contributing">Contributing</a></li>
    <li><a href="#license">License</a></li>
    <li><a href="#contact">Contact</a></li>
    <li><a href="#acknowledgments">Acknowledgments</a></li>
  </ol>
</details>

<!-- ABOUT THE PROJECT -->
## About The Project

<p align="center">
  <img src="assets/screenshots/hero.jpg" alt="Clock, music and countdown widgets on a Windows 11 desktop" width="100%">
</p>

Glasshouse puts countdowns, music controls, a clock with live weather and a fast search bar on your desktop. The widgets pick up the wallpaper behind them and adapt their tint, blur and contrast to match.

* **Adaptive:** glass turns light or dark to suit your wallpaper, and the accent colour comes from it too.
* **Small:** one executable of about 0.7 MB, with nothing else to install.
* **Private:** no account, no ads and no telemetry.

> Glasshouse works day to day and is still being improved, though updates may be slow while I'm busy with exams. See [what's new in each release](https://github.com/rishi-t-99/glasshouse/releases).

<p align="right">(<a href="#readme-top">back to top</a>)</p>

### Built With

* [![C#][CSharp-shield]][CSharp-url]
* [![.NET Framework][DotNet-shield]][DotNet-url]
* [![Direct2D][Direct2D-shield]][Direct2D-url]

It uses WinForms and the Win32 API, with no third-party libraries.

### Performance

| Metric | Value |
| :--- | :--- |
| Download size | about 0.7 MB |
| Idle CPU | about 0% |
| RAM | roughly 30 to 50 MB in Task Manager on my PC |
| External dependencies | None on Windows 11 x64 |

Measured on one machine, so your numbers may differ.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- GETTING STARTED -->
## Getting Started

### Prerequisites

* Windows 11 (x64)

### Installation

1. Download `Glasshouse.exe` from the [latest release](https://github.com/rishi-t-99/glasshouse/releases/latest).
2. Run it. The app is not signed yet, so Windows may show a warning. Choose **More info**, then **Run anyway**.
3. Right-click a widget or the tray icon and choose **Manage widgets...** to pick what to show.

To update, quit Glasshouse from the tray and replace the file. Your countdowns and settings are kept.

### Build from source

You only need PowerShell. No SDK or package restore is required.

1. Clone the repo.
   ```sh
   git clone https://github.com/rishi-t-99/glasshouse.git
   cd glasshouse
   ```
2. Build and run it in PowerShell.
   ```powershell
   .\build.ps1
   .\Glasshouse.exe
   ```

The script embeds the icon, the Inter font and the rendering engine in the executable.

### Uninstall

Turn off **Start with Windows** in Settings, quit Glasshouse from the tray and delete `Glasshouse.exe`. To remove your countdowns and settings too, delete `%APPDATA%\Glasshouse`, or `%APPDATA%\Luma` if you upgraded from an early version.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- USAGE EXAMPLES -->
## Usage

| Action | Result |
| :--- | :--- |
| **Left-click** (Countdown) | Toggle between exact time and approximate days |
| **Hover** | Reveal controls to add a countdown or move between pages |
| **Hover the source icon** (Music) | Show the name of the playing app |
| **Click the source icon** (Music) | Bring that app to the front |
| **Right-click** a widget | Open its menu. Switches and ticks apply at once and keep the menu open |
| **Click "Set city"** (Clock) | Choose a city when Windows does not share a location |
| **Alt+Space** | Open the search bar, once it is turned on |
| **Right-click** the tray icon | Show or hide widgets, open the widget manager or Settings |

**Widgets**

| Countdown | Music | Clock and weather |
| :---: | :---: | :---: |
| <img src="assets/screenshots/countdown.png" alt="Countdown widget showing days left" width="280"> | <img src="assets/screenshots/music.png" alt="Music widget with album art and controls" width="280"> | <img src="assets/screenshots/clock.png" alt="Clock widget with the Rings face and the temperature" width="280"> |

**Changing pages**

<p align="center">
  <img src="assets/screenshots/pages.gif" alt="A drop of glass gliding across the countdown widget to change events" width="434">
</p>

**Search bar**

<p align="center">
  <img src="assets/screenshots/search.png" alt="Search bar finding an app" width="640">
</p>

**Settings and widget manager**

<p align="center">
  <img src="assets/screenshots/settings.gif" alt="Switching between light and dark glass and moving through the Settings pages" width="341">
  &nbsp;
  <img src="assets/screenshots/show-hide.gif" alt="Turning the music widget off and on, so it melts away and forms again" width="239">
</p>

**Clock faces**

<p align="center">
  <img src="assets/screenshots/clock-faces.png" alt="Four of the clock faces: Classic, Rings, Roman and Dots" width="560">
</p>

_For settings, data locations and diagnostics, see the [guide](docs/guide.md)._

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- FEATURES -->
## Features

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

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- PRIVACY -->
## Privacy

- No account and no telemetry. Only weather and record label lookup use the internet. Everything else works offline.
- **Weather** in the Clock widget is on by default. While the clock is showing it, your location, rounded to about 11 km, is sent to [Open-Meteo](https://open-meteo.com/) every 20 minutes. The location comes from Windows, if you allow it, or from a city you choose. City names you look up are sent there too. A chosen city is saved on this PC. Turn off **Show weather** and the clock sends nothing.
- **Record label** lookup in the Music widget is optional and off by default. When you turn it on, the album and artist of the playing track are sent to [MusicBrainz](https://musicbrainz.org/). Results are kept in memory only, and no listening history is saved to disk.
- Search keeps file names in memory and never reads file contents. What you open from the bar is remembered in `search-opened.txt` on this PC so it can rank higher. Clear it with **Forget what I opened** in the tray menu.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- KNOWN LIMITATIONS -->
## Known Limitations

- The glass samples your static wallpaper. It doesn't show windows or animated wallpapers behind it.
- Windows 11 x64 only. Windows 10 is untested.
- Search finds names, not text inside files. Hidden folders, `AppData` and `node_modules` are left out.
- Weather needs an internet connection, and either Windows location or a chosen city.
- The executable is unsigned, so Windows SmartScreen may warn on first run.
- Music source detection has been tested with Spotify. Other players (Chrome, Firefox, Edge, VLC, Apple Music) have so far been tested only in simulation.
- Multiple monitors have not been tested on real hardware.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- ROADMAP -->
## Roadmap

- [x] Search bar
- [x] Clock and weather
- [x] App-wide accent colour
- [ ] Test with several monitors
- [ ] Test music with more players
- [ ] Signed releases

See the [open issues](https://github.com/rishi-t-99/glasshouse/issues) for proposed features and known issues.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- CONTRIBUTING -->
## Contributing

Bug reports, ideas and pull requests are welcome. For a bug, include your Windows version, display scaling and a screenshot if you can.

1. Fork the project.
2. Create a branch (`git checkout -b feature/your-feature`).
3. Run the offscreen checks (`.\Examples\verify.ps1`).
4. Commit your changes (`git commit -m "Add your feature"`).
5. Push the branch (`git push origin feature/your-feature`).
6. Open a pull request.

To build a widget of your own, start with the [engine guide](Engine/README.md).

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- LICENSE -->
## License

Distributed under the MIT License. See [`LICENSE.md`](LICENSE.md) for more information.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- CONTACT -->
## Contact

Rishi Tej - [LinkedIn][linkedin-url] - [@rishi-t-99](https://github.com/rishi-t-99)

Project Link: [https://github.com/rishi-t-99/glasshouse](https://github.com/rishi-t-99/glasshouse)

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- ACKNOWLEDGMENTS -->
## Acknowledgments

* [Inter](https://rsms.me/inter/), bundled under the [SIL Open Font License](Engine/Fonts/OFL.txt)
* [Open-Meteo.com](https://open-meteo.com/) for weather data, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
* [MusicBrainz](https://musicbrainz.org/) for record label data
* [Lucide](https://lucide.dev/) for icons, and [Simple Icons](https://simpleicons.org/) (CC0) for source app icons
* Material Symbols (Apache 2.0), used in the app icon, which was made with an online generator
* [Best-README-Template](https://github.com/othneildrew/Best-README-Template) for the layout of this page

See [`THIRD_PARTY_NOTICES`](THIRD_PARTY_NOTICES) for the full list. Spotify, Apple Music, YouTube, VLC and browser names and logos belong to their owners. Glasshouse is not affiliated with or endorsed by them.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- MARKDOWN LINKS & IMAGES -->
[contributors-shield]: https://img.shields.io/github/contributors/rishi-t-99/glasshouse.svg?style=for-the-badge
[contributors-url]: https://github.com/rishi-t-99/glasshouse/graphs/contributors
[forks-shield]: https://img.shields.io/github/forks/rishi-t-99/glasshouse.svg?style=for-the-badge
[forks-url]: https://github.com/rishi-t-99/glasshouse/network/members
[stars-shield]: https://img.shields.io/github/stars/rishi-t-99/glasshouse.svg?style=for-the-badge
[stars-url]: https://github.com/rishi-t-99/glasshouse/stargazers
[issues-shield]: https://img.shields.io/github/issues/rishi-t-99/glasshouse.svg?style=for-the-badge
[issues-url]: https://github.com/rishi-t-99/glasshouse/issues
[license-shield]: https://img.shields.io/badge/license-MIT-blue.svg?style=for-the-badge
[license-url]: LICENSE.md
[linkedin-shield]: https://img.shields.io/badge/-LinkedIn-black.svg?style=for-the-badge&logo=linkedin&colorB=555
[linkedin-url]: https://www.linkedin.com/in/rishi-tej-212aab380/
[CSharp-shield]: https://img.shields.io/badge/C%23-512BD4?style=for-the-badge
[CSharp-url]: https://learn.microsoft.com/dotnet/csharp/
[DotNet-shield]: https://img.shields.io/badge/.NET_Framework-512BD4?style=for-the-badge&logo=dotnet&logoColor=white
[DotNet-url]: https://dotnet.microsoft.com/download/dotnet-framework
[Direct2D-shield]: https://img.shields.io/badge/Direct2D-0078D6?style=for-the-badge
[Direct2D-url]: https://learn.microsoft.com/windows/win32/direct2d/direct2d-portal
