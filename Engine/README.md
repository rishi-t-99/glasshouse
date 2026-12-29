# Glasshouse.Rendering

This directory builds independently of Countdown and Tests. It targets x64 Windows with the built-in .NET Framework compiler, Direct2D, GDI+ and Windows Forms. No package restore is required.

## Try a second widget

From the repository root in PowerShell, run

```powershell
& .\Examples\build.ps1
& .\Examples\bin\NoteCard.exe
```

Open NoteCard.png in the working directory. The example draws a differently sized card on a synthetic background. Its only project reference is Glasshouse.Rendering.dll. Start with Examples/NoteCard.cs and change the drawing inside the Graphics block.

## Build your own host

1. Run `& .\Engine\build.ps1`. Reference the resulting Engine/Glasshouse.Rendering.dll in your x64 project and import `Glasshouse.Rendering`. Ship the DLL beside the host and retain Fonts/OFL.txt. For a single executable, follow the parent build script and compile the engine sources with Inter-Regular.gz, Inter-Bold.gz and OFL.txt as embedded resources.
2. Keep a TypeKit and a Frost alive for the window. Create GlassCard with a display scale multiplied by widget zoom, then width, height and corner radius in logical units. Recreate the card after a size or DPI change. The bitmaps include room for the outer shadow.
3. For real wallpaper, call Frost.Reload() at startup. Pass monitor bounds and the top-left of the entire window in physical desktop pixels to RenderGlass. Pass the accent and GlassStyle. Reuse the cache across moves. A WallpaperWatcher can watch Frost.ThemeFolder and handle shell notifications. See App/Shell.cs for integration. SetTestMap transfers ownership of the supplied test bitmap to Frost.
4. Clear Content to transparent before redrawing. Use Setup on a fresh Graphics to transform into card coordinates. Use Ink for theme-aware text. Keep stationary overlays on Chrome. Compose the layers and present Frame. The card owns Back, Content, Chrome and Frame. Dispose the card before its fonts.
5. For paging, give PageMotion the logical page width and call Step with +1 or -1 and elapsed milliseconds from a monotonic clock. Reuse the same motion object when clicks overlap. Render via PagePixels.DrawSlide using the physical PageWidth and a callback for page bitmaps. Keep the glass and Chrome separate. Request display frames only while moving.
6. Keep your model, persistence, tray actions and input handling in your host. Give each app its own preferences directory. The renderer does not need countdown data.

## Memory and image quality

Straight portions of the glass rim share coefficients. The image still carries its own grain. Page resampling uses row buffers. The countdown host releases transition layers after use and retains the blurred monitor cache so dragging can sample it immediately.
