# Glasshouse for Windows

Open Glasshouse.exe once. If you use the Open Glasshouse shortcut, it launches the same app. Quit from the tray before replacing the executable. It uses Windows Forms, Direct2D, GDI+ and the .NET Framework that ships with Windows 11. No packages are needed.

- Drag the event name or the bottom date to move the glass. Right-click for the menu.
- Click the countdown to switch between days and seconds. The arrows cycle through events. Hover and click + to create one. The green house tray icon opens the editor.
- Normal, Desktop only, Always on top, Lock position and Reset position are in the menu under Position. Start with Windows is in the widget manager, the tray menu and Settings. Startup remains opt-in. The option is disabled where Windows blocks access to the startup key.
- New installs use %APPDATA%\Glasshouse\countdowns.json. Upgrades keep using the existing %APPDATA%\Luma profile, including its settings, unless a Glasshouse profile already exists. The first native save keeps the previous JSON as countdowns.json.before-native, and each later save keeps the version before it as countdowns.json.bak. If the list is damaged, Glasshouse keeps a copy named countdowns.json.damaged with the date, restores the last good backup or starts a new list, and tells you which. Changes from a second copy are detected before overwriting.
- Choose **Manage widgets...** in any menu to show, hide, find or reset each widget. The tray menu also has a switch for each one. Music works without Countdown. If every widget is hidden, use the tray icon to bring one back.
- When Windows refuses access to media controls, Music shows “Music unavailable” with the reason. Problems are recorded in errors.txt beside the settings, without track, album or event names. The log restarts at 64 KB and is never sent anywhere.
- Approximate targets use local noon. Early, middle and late use the 5th, 15th and 25th, early year uses February 15, and next summer uses the next May 15. Relative months clamp to the end of the target month.
- Right-click the widget or tray icon and choose **Settings...**. Select Auto, Light or Dark, adjust the glass and size, then click Apply. Cancel and Esc restore the previous settings. Reset defaults previews Auto, Medium, 49% tint, 24 px blur, Match display, desktop only, unlocked and snapping enabled. Startup changes take effect on Apply.
- Two static cuts of Inter 4.001, regular and bold, are embedded compressed and loaded privately. They keep every character and leave out the variable axes and layout tables that Windows Forms does not use. Copyright 2016 The Inter Project Authors (https://github.com/rsms/inter). The SIL Open Font License 1.1 is in Engine/Fonts/OFL.txt and embedded as OFL.txt.
- Day mode schedules the next countdown change. Live mode uses short transitions and an alarm aligned to each second. Windows reduced motion settings disable those transitions. Reaching zero stops the countdown timer.

## Size and appearance

1. Right-click and choose **Settings...**. Try Small (75%), Medium (100%) and Large (150%), or adjust Size in 1% steps. The widget draws at the selected size multiplied by Windows display scaling. It moves inward or limits its size when space is tight. The controls in the dialog stay at the Windows scale.
2. Apply saves the new preferences in `settings.txt` alongside the countdown file. Glasshouse reads the previous tint and size files when this file is absent. Your existing countdown file continues to store position, lock and topmost state.
3. Compare the days and live views at Small and Large. Hover to reveal add, menu and arrow controls. Approximate dates retain their badge. Use the arrows or click a dot to switch countdowns.
4. Switch between Light and Dark. A frosted edge rises for Light and falls for Dark in about half a second. Turning off Windows animation effects makes this change instant.
5. In Auto, drag from a dark area to a bright area and back. The glass adapts over 250 ms. Each window samples its own wallpaper area. Separate brightness thresholds avoid flicker. Mixed backgrounds get extra tint.
6. Small text uses a minimum opacity and Glasshouse checks the rendered glass after tint, blur and grain. It adds a neutral tint when the weakest text contrast would fall below the target. The check includes the backing of the APPROX badge. Contrast is measured using sRGB relative luminance and the designed opacity of fully covered text. Fading animation frames and partially covered glyph edges are excluded.

## Search bar

Right-click the tray icon and open **Search** to turn it on, choose Alt+Space, Ctrl+Space or Ctrl+Alt+Space, and add folders outside your user folder. If another app already uses the shortcut, the widget manager says so. Choose another one.

Drag the bar by any part that is not typed text or a result. Its place is saved, and **Reset position** in the Search menu returns it to the upper middle. Near the bottom of the screen the results open upwards.

Up, Down and Tab move through results. Esc clears the text, then closes the bar. Windows shortcuts such as Ctrl+A, Ctrl+C and Ctrl+V work in the field. Every word has to match the name, its initials or the folder it is in, in any order. Words such as photos, videos, music and documents also match files of that type, newest first. Shortcuts on your desktop rank with apps, and one that repeats an installed app is left out. Support files such as .ini and .dll come last unless you type the ending. A typing mistake is allowed when the exact letters find fewer than three results.

The first scan runs in the background after you turn search on and each time Glasshouse starts. After that, Windows reports new, renamed and deleted files. A full scan every hour covers anything missed. The list holds up to a million names, in memory only. **All built-in drives** in the Search menu is on by default. Turn it off to search only your user folder, your picture, video, music and document folders and any folders you add, which uses less memory. Windows, Program Files, ProgramData and game library folders are always left out. Hidden and system items, links, AppData, node_modules and folders starting with a dot are skipped. Files that are only in the cloud keep a plain icon, because a thumbnail would download them. The shortcut, folders and on/off choice are in `search-v1.txt` beside the settings.

Run `.\Examples\verify.ps1 -Search` to check matching, sums and live updates in a temporary folder. It also reports how many installed apps Windows lists.

## Countdown auto cycle

Turn on **Auto cycle** in the Countdown menu or under **Settings → Countdown**. It is off by default and needs at least two events. The default waits 3 idle minutes, then moves on every 30 seconds. Choose a delay of 1, 3, 5 or 10 minutes and an interval of 10, 30 or 60 seconds. Interacting with the widget restarts the delay. Cycling pauses when the widget is hidden, covered by a fullscreen app or using reduced motion. **Return to first** repeats the full delay after each loop. **Stay on events due within 24 hours** holds the displayed event until its deadline or until you move on yourself.

## Motion and behaviour

- Right-click and open Settings. Press Ctrl+Tab to switch tabs. Under Motion, Match display is recommended. Select 60 fps, 30 fps or Custom to cap motion and dragging. For Custom, select the number, type a value from 10 to 500 and press Enter, or click the minus and plus buttons. The display limits the effective rate. **Animation speed** sets how fast widgets, menus and windows form and melt: Normal takes 560 ms for a widget and 260 ms for a menu, Slow is 1.6 times that and Fast is 0.62 times. Popups melt in three quarters of the time they take to form. Choosing a speed replays the effect on the settings window. The glide between Settings pages follows it too, and takes 720 ms at Normal. Reduce motion skips slides, rolls, theme transitions and popup animation.
- Under Behaviour, choose Normal for a regular stacking order, Desktop only to keep the widget behind other windows, or Always on top. Lock position disables dragging.
- Drag the title or footer to the top centre or any corner of the monitor’s working area. The visible card sits 14 logical pixels from each snapped edge, independent of widget size. The gap follows Windows display scaling. Positions on the previous exact snap points update when Glasshouse opens. The edge catches within about 18 logical pixels. Release to place the widget, drag away by more than 36 logical pixels to break free, or hold Shift to bypass snapping. Turn off Snap to desktop to disable it.

## Testing motion

1. Click the right arrow, then the left. A drop of clear glass glides across the card over 720 ms, from the right for next and from the left for previous. The old page softens ahead of it and the new one comes into focus behind it, without a bounce. Text bends under the edge of the drop. The glass, navigation arrows and dots stay in place. The active dot updates with your selection.
2. Click several times before the slide ends, then reverse direction. The next movement should start at the current position and settle on the last selection.
3. Click the countdown to show live time. Watch a single second change, then a minute rollover. The changing digits should roll up over 390 ms while adjacent numbers and labels stay put.
4. Change the Windows desktop picture. The background crossfades over 520 ms after the new wallpaper has loaded. When you drag the widget, the crop follows immediately.
5. With animation effects disabled in Windows, repeat the steps. All changes should be immediate.

Motion uses elapsed time and Windows compositor timing to follow the selected frame rate. A new frame is requested only while a transition is active. The benchmark measures eight next/previous slides separately from digit animation and idle time. It counts display callbacks that present frames from the first presentation to the last, excluding pauses between slides.

## Testing the menu and settings

1. Right-click each widget and the tray icon. Each has its own commands. All form from a drop of clear glass at the pointer in about a quarter of a second when Windows animations are enabled. Try the menu near the screen edges.
2. Move through the rows using Up, Down, Home and End, or type a first letter. Enter or Space activates the highlighted action. Right opens a submenu and Left or Esc returns from it. Switches and ticks leave the menu open. Esc and clicking outside dismiss the menu. Move the pointer diagonally into a submenu and check that it stays open.
3. Choose **Manage widgets...**. Turn each widget off and on, then try Find with another window covering the widget. It should return behind that window after about two seconds.
4. Choose **Settings...**. Use Tab and Shift+Tab to move between controls. On the slider, arrows adjust the value, Shift+arrows make larger changes, and Home and End select the extremes. Enter on the slider applies the preview. Esc restores your previous appearance.

## Testing the countdown editor

1. Right-click the widget and choose **Edit countdown**. The title bar moves the window. The event and note fields support native selection, undo and paste.
2. Select the date to open the calendar. Click the month heading to choose a month or click it again to choose a year. Use the arrows or Page Up and Page Down to browse. Enter selects and Esc dismisses the picker.
3. Select the hour, type 1007 and press P for 10:07 PM. The two hour digits should be fully visible. Select any segment and use Up and Down or the small chevrons to change it.
4. Try an estimated date in **When**, then choose Cancel. Reopen to verify the old schedule was preserved. Use Save to keep intentional changes.

## Testing the glass

1. Place the widget across a bright and dark boundary in a static wallpaper. The glass should pick up the local colours as you drag. Switch the Windows picture while Glasshouse stays open and check that the glass refreshes without moving it. Try changing back with the widget in the same place. Look for a narrow highlight, a gentle bend at the edges and a soft shadow without a dark rectangle.
2. Open **Settings...** and try all three appearances. At Medium and 100% display scaling the clear end uses 10% tint and a 12 px blur radius. The tinted end uses 75% and 32 px. Click Apply and reopen Glasshouse to check that it remembers the setting. Try Cancel on the next change.
3. If there are two monitors with different pictures, drag to the other display and back. Check both desktop mode and always on top. Neither mode captures other windows.
4. In days view move the mouse away and allow the widget to settle. Look for 0% CPU in Task Manager. Live time will still wake once per second.

## How the surface works

On a single display Glasshouse checks the current Windows desktop picture first. With multiple displays it queries the shell for each monitor's wallpaper and placement. When the shell service is unavailable the widget uses the system wallpaper, so different images may appear identical in that case. A solid desktop colour is used when there is no readable image. Center, tile, stretch, fit, fill and span are supported. Animated wallpapers are outside the scope of this build.

Each monitor has a wallpaper cache at one quarter of the monitor width and height. Windows' wallpaper fit and position are applied in desktop coordinates. Direct2D runs the Gaussian blur and saturation pass at the reduced resolution. Changes to the picture, its placement, monitor setup or effective blur radius invalidate that pass. Popups use a separate cache if they need more blur. A metadata check at the end of a drag catches missed wallpaper notifications.

During a drag, the compositor wakes a worker that requests at most one pending update. The window thread uses the latest pointer position to sample the relevant portion of the cached image. A precomputed per-pixel map refracts the rim over an 11 px band. The window receives its new coordinates and its glass, text and icons together in a single UpdateLayeredWindow call. Releasing the mouse stops the worker. The countdown's existing animations and day alarm remain independent of the drag clock.

## Testing drag performance

1. Drag the title or the footer slowly across an obvious change in your wallpaper, then reverse quickly several times. The blurred boundary should move across the card with the pointer. Release and watch for a delayed jump.
2. Try dragging while the seconds roll, then enable Lock position. In days view with the pointer away, check idle CPU.
3. Build with `.\build.ps1 -Checks`. From a writable scratch folder run Glasshouse.exe --drag-test to produce drag.txt. It uses a synthetic countdown and scripted pointer paths through the real window presentation code. It leaves the desktop refresh rate alone. Tests cover 30, 60, custom 90 and the active monitor's refresh rate. The last run moves only 110 px per second so that some refreshes intentionally reuse a position on fast displays.
4. Each run lasts about three seconds. FPS counts submitted glass frames, work time measures sample through presentation, and interval includes the wait for the next refresh. Misses estimate the difference between expected refresh opportunities and delivered callbacks. Unchanged positions are counted separately. These are application measurements, not a scanout capture. Memory is process working set and private bytes in MiB. Compare runs at the same DPI and wallpaper.

## Reusing the renderer

Start with [the engine guide](../Engine/README.md) and [the note card](../Examples/NoteCard.cs). The engine builds by itself. The normal app build includes the same source and font in Glasshouse.exe so the shortcut and startup path stay the same.

- Engine contains the glass, type, display scheduling, surfaces, menus, snapping, preferences and page motion.
- App contains the shared tray icon, widget manager, menus, preferences, startup setting, error log and the list of widgets. To add a widget, implement IDesktopWidget, return a WidgetSlot with a title, description and icon as in Music/Host.cs, and add it to the list in App/Shell.cs. It then appears in the manager and tray menu.
- Search contains the matcher, file index, app list and icons, and the bar. It is not a widget, so it is not in the widget list.
- Clock contains the clock. It derives from CardWindow in App, which supplies glass, dragging, snapping, layers, the menu and effects. Start there for a new widget.
- Countdown contains the event model, storage, editor, countdown layout, digit animation and window logic.
- Tests contains the existing app diagnostics. The isolated runner in Examples excludes the app entry point.

Run `& .\Examples\verify.ps1` from the repository root in PowerShell for offscreen checks of motion, the settled frame, seconds redraws, cached wallpaper placement and contrast. It writes to Examples/test-output. It uses generated events and backgrounds. For display timing, use a live window on the target monitor.

## Building and testing

Run build.ps1 from the repository root. It embeds assets/Glasshouse.ico and the font. The normal build leaves the diagnostics out. Run `.\build.ps1 -Checks` to include them. Then run Glasshouse.exe --preview to save a sample render to the working directory. Run Glasshouse.exe --test from a writable test directory for synthetic event checks, an isolated window, a timed process benchmark and an editor render. The benchmark reads the existing countdown list for compatibility and writes synthetic events to test-state.json and mock appearance settings to test-glass.txt. The metrics log also records blur passes and wallpaper decodes during idle and live tests. Synthetic tests cover monitor boundaries, the slider endpoints, appearance changes, contrast, crop reuse and wallpaper placement. The test window also exercises moving between crops, a missed change, a generic settings broadcast, a slideshow notification and replacing a temporary picture in place. The contrast test renders bright, dark, mid-grey, busy and split backgrounds and records minimum contrast in metrics.txt. The contrast.png sheet shows Auto with the glass slider at Clear. Tests use synthetic files and leave the Windows wallpaper unchanged. It hides the tray icon and leaves startup settings untouched. Its working set includes shared Windows components and test code. Results depend on scaling, machine load and OS settings.

## Clock weather and the accent colour

Right-click the clock. **Show weather** turns the temperature on or off. **Weather location** uses the location from Windows, or a city you choose. If the corner says **Set city**, Windows did not share a location. Click it to choose a city, or allow desktop apps under Windows Settings, Privacy & security, Location. The same menu has a **Fahrenheit** switch. A reading older than three hours is hidden.

**Accent colour** is one setting for the whole app, here and under Settings, Appearance. The first choice takes the strongest colour in the wallpaper on that monitor and changes with it. Grey wallpapers use blue. It colours switches, sliders, buttons and selections, the clock's seconds, hands, rings and weather icon, and lightly tints the glass. In the countdown editor, the first glass accent (A) follows it.
