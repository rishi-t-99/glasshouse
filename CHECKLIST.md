# Glasshouse · Music and Countdown verification

> Historical results for commit `fb0d4d7`. The subsequent layout update unified card heights, changed source hover, and added automatic hiding. See [README.md](README.md#music) for current behaviour.

Local Windows build, 22 December 2026. The pre-change commit is `3a72a4d` on the local `music` branch. No remote push. The existing Open Glasshouse shortcut still targets the same executable.

**Done** means implemented and checked in code or a reproducible test. **Partly done** identifies a limit on implementation or verification. **Skipped** identifies a test that could not run. Test data was isolated from the installed profile.

## Shared widgets

| Request | Status | Evidence or limit |
| --- | --- | --- |
| Save a commit first | Done | Saved all source, assets, font, tests and build scripts before editing. |
| Preserve existing events and preferences | Done | No live profile writes. A temporary legacy profile reopened with the saved event and scale. The reader supports both nine-field and extended settings. |
| Keep Countdown behaviour | Done | Existing day and live views, digit rolling, partial second updates, event editing, alarms, snapping and Windows positioning remain. Paging now takes 550 ms instead of 500 ms. Long titles now follow the shared text preference. |
| Maintain performance | Partly done | Idle stayed at zero in the measured day view. Live CPU increased in the tests below. Hardware player load remains unverified. |
| Corner radius, padding, shadows and rim | Done | Same GlassCard and Lens at every scale. Medium uses 31 px corners and 23 px padding. Both silhouettes were compared in the render tests. |
| Text, weights, opacity, icon sizes and stroke | Done | WidgetKit and TypeKit supply shared Inter title, body, caption, secondary ink, icon and pager metrics. Role-specific differences are listed below. |
| Pager, dots, fading arrows, hit areas, hover and keys | Done | A single Pager draws, hit-tests and maps Left/Right and Page Up/Down. Five visible dots maximum. The same 165 ms reversible reveal drives both pagers. Click a Countdown pager control to give it keyboard focus without activating on drag. |
| Spring, 96% content size, 8 px overshoot and one recoil | Done | Both use PageMotion and PagePixels. The 550 ms trajectory peaks at 396 ms and recoils 1.2 px at 489.5 ms. Glass shrinks to 98.5% around a fixed wallpaper sample. |
| Reverse, rapid input and reduced motion | Done | Mirrored motion, uninterrupted position and velocity, repeated input, a 100-skip burst, instant settling and bounded art retention passed. |
| Shared hover, marquee, empty state and focus | Done | Shared fades, masked 24 px/s text with a 1.5 s lead-in, 0.9 s end hold and two-em gap. Delays use a timer. Short lines stay still. Shared two-line empty view and keyboard outline. |
| Shared menu entries and settings | Done | Both menus use the same builder for settings, text, lock, layer, startup, Music visibility and quit. Both open the same Appearance, Motion, Behaviour and Widgets sections. Keyboard and persistence tests passed. |
| Font, tabular numbers and ellipses | Done | Inter, fixed digit cells and the same single-line format. Reduced motion and Off use ellipses. Both widgets support Always scroll, Hover only and Off. |

## Source marks and play control

| Request | Status | Evidence or limit |
| --- | --- | --- |
| Verify every Iconify page | Done | All nine pages displayed CC0 1.0. Each row in [THIRD_PARTY_NOTICES](THIRD_PARTY_NOTICES) links to its individual page. This describes the set licence and does not grant trademark rights. |
| Spotify, Apple Music, YouTube Music, YouTube, VLC, Chrome, Firefox, Edge and Brave | Done | All nine SVGs and corresponding 96 px alpha masks were checked in the application resources. Only a source identified by Windows is shown. A browser that identifies only itself gets the browser mark. |
| No icon dependency, runtime downloads, branding or marketing use | Done | Local SVGs and masks are embedded by the C# build. Only the source badge draws them. The Glasshouse application icon is unchanged. |
| Small monochrome marks matching Light, Dark and Auto | Done | 14 logical px in the current text colour at 170/255 opacity. |
| Generic music, video, browser and local-file icons | Done | Lucide paths, including the generic note when Windows cannot establish a category. App classification depends on the session identifier. |
| Notices and trademark disclaimer | Done | Bundled notices cover all source marks, fallback paths and Inter. README includes ownership and non-endorsement. |
| Icon at rest, reversible spring reveal to the left, no reflow | Done | Name width is reserved from measured text. The name fades and slides on hover or keyboard interaction. Small hides it. The art, title origin and transport stay fixed. |
| Remove underline and mouse focus | Done | Removed the underline drawing code. Mouse input clears keyboard focus styling. A keyboard-only outline uses the shared focus renderer. The play and pause glyphs have no surrounding circle. |

## Sessions

| Request | Status | Evidence or limit |
| --- | --- | --- |
| Every playing or paused session gets a page | Done | Enumerates Windows sessions and subscribes by session object, including multiple sessions with the same app ID. Live service verification is listed below. |
| Close a page and slide to the next | Done | Detaches handlers, invalidates late reads, releases art, selects the adjacent page and handles last-session closure. Simulated removal passed. |
| One source hides the pager | Done | Shared draw and hit logic both disable it below two pages. |
| Follow new playback and hold manual selection | Done | Tests cover 999 ms, 1 s, 9.999 s and 10 s. Auto follow is default. Manual is available in Settings and the Music menu. |
| Skip transient sources | Done | A source must keep playing for one second before it takes over. Short sessions may still appear as pages while Windows lists them. Longer ads cannot be distinguished reliably from music by duration alone. |
| Independent title, art, progress, controls and icon | Done | Mock sessions with identical titles but different art, durations, capabilities and sources passed. Changing pages cancels scrubbing. |
| Dim pause and animate only the visible page | Done | Hidden sessions retain data without frame timers. Paused and empty states settle. Long visible text can still scroll by choice. Two layers are temporarily cached during a slide. |

## Optional record label

| Request | Status | Evidence or limit |
| --- | --- | --- |
| Verify API rules before development | Done | [MusicBrainz API](https://musicbrainz.org/doc/MusicBrainz_API) and [rate limits](https://musicbrainz.org/doc/MusicBrainz_API/Rate_Limiting) require at most one request a second and an identifying User-Agent with a contact route. Noncommercial access is free. Commercial use requires arrangements with MetaBrainz. |
| Off by default, explicit privacy text, offline base | Done | Settings and README explain album and artist transmission. Disabled mode cancels lookups and clears the memory cache. No application history file or remote icon calls. |
| Delayed background requests, timeout and rate cap | Done | Four seconds of uninterrupted visible playback. HTTPS with Glasshouse/2.0 and the maintainer profile. Starts separated by at least 1.1 s. 10 s request timeout and 30 s total deadline. Failure leaves the label hidden. |
| Per-album memory cache and privacy | Done | Up to 16 albums. The album search sends album and artist. Release detail requests use IDs. Song title, count and duration are compared locally. No disk cache for HTTP results. |
| Match release, artist, title and count or duration | Done | Exact case-insensitive album, artist and track comparisons after Unicode normalization. Uses count or duration within two seconds. Both must agree when available. Rejects incomplete searches and more than 12 candidates. |
| Prefer original and avoid guesses | Done | Earliest verifiable official matching edition wins. Conflicting labels with overlapping dates, unknown dates or equal dates stay hidden. Missing, [no label] and [unknown] are ignored. |
| Quiet lower-right text, marquee, fade, unmatched sources | Done | Shared caption and scrolling, 240 ms fade or immediate display in reduced motion. Skips ambiguous browser sessions, ordinary YouTube videos and missing metadata. |
| End-to-end MusicBrainz service | Partly done | Public requests returned real records for two editions of Blonde and an indie release. Native app requests failed to connect or receive a response in this environment. Other requests returned HTTP 503. No successful live label display is claimed. |

## Tests and remaining verification

| Test | Status | Result |
| --- | --- | --- |
| Build the application and standalone rendering engine | Done | Both compiled for x64 with the installed .NET Framework compiler. The standalone script was unsigned, so the engine was compiled directly. No new dependencies. |
| Installed players | Skipped | Windows denied access to the media session manager with 0x80070005. Spotify, Chrome, Firefox, Edge and VLC were detected. None could be controlled live. Apple Music, Brave and separate YouTube apps were not identified in Start Apps. Local playback was not verified live either. |
| Spotify plus browser, close, pause, rapid skipping | Partly done | Simulated two players, a duplicate browser identifier, continued playback, manual hold, removing the selected page, different controls, identical titles, scrubbing and repeated reversals. Actual Windows player routing is outstanding. |
| Well-known album and reissue | Partly done | MusicBrainz returned Frank Ocean’s Blonde with Nikes on both 17-track editions. The 2016 record lists Boys Don't Cry and the 2022 record lists Blonded. Earliest-release selection passed separately with fixtures. |
| Indie release | Partly done | The MusicBrainz search for Black Country, New Road’s Ants From Up There returned ten candidates. One verified detail record had 19 tracks and the label Ninja Tune. This is insufficient to confirm the intended ten-track edition. |
| Unknown track, offline and rapid skips | Partly done | Unknown song, mismatched duration, missing labels, incomplete answers, transport failure and 100 cancelled requests passed locally. The public unknown-album request returned 503. Live skip-to-label timing remains unverified. |
| Small, Medium and Large × Light, Dark and Auto × bright, dark and busy | Done | Offscreen rendering passed 135 source/theme combinations, 27 expanded-card combinations and 54 additional cases, including dark and bright covers. Checked both countdown views, long text and 291 scrubs. Lowest measured accent-to-glass contrast was 3.351:1. |
| Saved data, settings and menus | Done | Test profiles only. Settings keyboard traversal, menu dismissal, new options, old settings, popup placement, reduced motion and second-only redraws passed. |

Run `.\Examples\verify.ps1` for the offline checks. Add `-Panels` for the mock windows and menu checks, or `-MusicBenchmark` to measure the two widgets. The separate `-LabelProbe` contacts MusicBrainz with public example albums.

### Measured performance

Synthetic windows, Windows 144 Hz session, Direct2D WARP. CPU is a percentage of one logical core. The five-second day-view idle sample used a short title. Live figures include the countdown’s digit animation. Presentation counts are calls to the layered window and can exceed physical refresh. Treat the CPU figures as individual samples, not a guarantee.

| Measurement | Checkpoint | Updated |
| --- | ---: | ---: |
| Day view and paused Music, CPU | 0.000% | 0.000% |
| Day view and paused Music, private memory | 46.68 MiB | 45.85 MiB |
| Day view and playing Music, CPU | 4.694% | 3.124% |
| Live countdown and paused Music, CPU | 1.405% | 3.593% |
| Paused Music presentations per second | 0.0 | 0.0 |
| Live countdown and playing Music, CPU | 8.601% | 9.375% |
| Continuous skips, presentations per second | 138.4 | 145.0 |
| Continuous skips, CPU | 42.876% | 38.384% |
| Continuous skips, private memory | 48.66 MiB | 48.32 MiB |
| Executable size | 1,244,672 bytes | 1,303,040 bytes |

The first shared slide test fell to 127.3 presentations/s. Caching the two visible layers and reusing unchanged glass recovered the lost throughput. Live CPU fluctuated across runs. With paused Music and the live countdown the updated runs ranged from 1.564% to 3.593%. Music presented no frames while paused. The live CPU increase needs a longer hardware comparison.

Offscreen timings are medians of three alternating 300-frame runs per build, in milliseconds. Dragging used cached wallpaper and caused no new blur passes.

| Render path | Median before → after | 95th percentile before → after |
| --- | ---: | ---: |
| Music 100% | 0.251 → 0.232 | 0.438 → 0.335 |
| Countdown days 100% | 0.169 → 0.162 | 0.273 → 0.236 |
| Drag 100% | 0.712 → 0.690 | 0.971 → 0.966 |
| Music 150% | 0.429 → 0.393 | 0.614 → 0.584 |
| Countdown days 150% | 0.355 → 0.343 | 0.575 → 0.546 |
| Drag 150% | 1.577 → 1.502 | 2.409 → 1.983 |

### Remaining differences and reasons

| Difference | Reason |
| --- | --- |
| Card height and pager placement | Countdown is 336 × 160 logical px. Music is 336 × 128 for one source without labels and 336 × 160 with multiple sources or labels enabled. A label reserves the right footer and moves the identical pager left. The reserved row avoids resizing each time a lookup finishes. |
| Main content | Countdown prioritizes large day digits or four time fields, an approximation badge, a note and a date. Music needs album art, artist, album, time rail and transport. The cover has its own small shadow and edge. |
| Type and symbols | Common roles use the same type tokens. Large countdown digits, a lighter tilde, day units, fixed-width track times, smaller source names and transport glyphs use role-specific metrics to fit their respective content. |
| Hover and keyboard | Countdown exposes add and menu buttons, and clicking the number changes views. Music swaps album text for transport and timestamps, reveals a name except at Small and supports Tab, Enter and Space. Its single-source arrow keys skip tracks. The pager maps Left/Right identically when multiple pages exist. Countdown remains non-activating on ordinary desktop clicks. |
| Empty and paused | The same empty-state renderer prompts for a new event or reports Nothing playing. Only a player can be paused or scrubbed. |
| Tint and motion | Countdown uses event colour, digit rolls and a clock-based alarm. Music uses artwork tint, contrast-checked progress, a playback morph and a fading source. Transport, rail and source stay anchored while the track layer moves. The underlying page spring and compositor are shared. |
| Page order and storage | Events use the saved list and selected index. Players use transient Windows sessions, auto follow or manual choice. Only the Music window’s visibility and position persist separately. |
| Commands | Countdown owns New, Edit, day/live view and its position reset. Music owns Auto follow and Manual. Its drag position is independently persisted. Both use the same settings window and common commands. |
| Networking | Only Music can opt into MusicBrainz. Countdown has no need for album metadata. |
