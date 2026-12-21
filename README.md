<img src="assets/Glasshouse.png" width="76" height="76" alt="Glasshouse icon">

# Glasshouse

Lightweight, offline desktop widgets for Windows 11. The first widget is a countdown that adapts to the wallpaper behind it.

Switch between days and live time with a click. Hover to add a countdown or move between events. Right-click to adjust the glass, size, motion and window behaviour.

## Build and run

On Windows 11 x64, open PowerShell in the repository root and run

```powershell
.\build.ps1
.\Glasshouse.exe
```

The build embeds the icon, Inter font and rendering engine in one executable. No package restore is needed. See [requirements.txt](requirements.txt) for the Windows components used.

## Project

- [Countdown](Countdown/) contains the widget, editor and local storage.
- [Glasshouse.Rendering](Engine/README.md) is the reusable C# glass renderer.
- [Note card](Examples/NoteCard.cs) shows how to draw a second widget with the engine.
- [User and testing guide](docs/guide.md) covers settings, data locations and diagnostics.

Run `.\Examples\verify.ps1` for offscreen checks using generated events and backgrounds.

Inter is included under the [SIL Open Font License](Engine/Fonts/OFL.txt).
