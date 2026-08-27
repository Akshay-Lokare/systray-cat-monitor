# Cat Task Runner

A little cat that lives in your Windows **system tray** (the notification
area next to Wi-Fi, volume, and battery) and runs faster as your CPU or RAM
usage climbs. Inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365).

## Run it

```
dotnet run
```

A cat icon appears in the notification area (bottom-right, near the clock).
**Windows hides new tray icons by default** — click the little `^` arrow
next to the visible icons to find it, then drag it out to pin it
permanently. Hover over it to see live CPU/RAM in the tooltip. Right-click
→ Exit to quit.

## How it works

- **`Services/SystemMonitor.cs`** — reads live CPU% (via `GetSystemTimes`)
  and RAM% (via `GlobalMemoryStatusEx`) directly from the Win32 API. No
  extra NuGet packages needed.
- **`Services/CatStateCalculator.cs`** — maps a `SystemLoad` reading to a
  `CatState` (`Walk` / `Run` / `Sprint`) using two percentage thresholds.
- **`Assets/Cat/cat_0.png` … `cat_4.png`** — the actual running-cat sprite
  frames from [RunCat 365](https://github.com/runcat-dev/RunCat365)
  (Apache-2.0, see `NOTICE.md`), embedded as resources so the built app
  stays a single `.exe`.
- **`Services/CatIconFactory.cs`** — loads those 5 embedded PNGs once at
  startup and converts each to a real Win32 `Icon` (cached, so we're not
  re-decoding images on every animation tick).
- **`TrayCatApplication.cs`** — owns the `NotifyIcon` and two independent
  timers:
  - an **animation timer** that continuously loops through the 3 frames,
    forever — this is what makes the tray icon look like it's running;
  - a **metrics timer** (every 1s) that re-reads CPU/RAM and, if the state
    changes, speeds up or slows down the *animation timer's interval*.

  Important: the 5 frames never change. What changes between Walk / Run /
  Sprint is purely **how fast** those same 5 frames cycle (260ms → 130ms →
  65ms per frame) — exactly how a flipbook looks like it's moving faster
  when you flip the pages quicker.
- **`Program.cs`** — the entry point. There's no window at all; the tray
  icon is the entire UI, kept alive by `Application.Run()`.

## Tuning

- **Gait speed per state**: `AnimationIntervalMs()` in `TrayCatApplication.cs`
  (milliseconds per frame — lower = faster looking run).
- **Load thresholds**: `RunThreshold` (35%) / `SprintThreshold` (70%) in
  `Services/CatStateCalculator.cs` (percent, 0–100).
- **Poll rate**: `MetricsInterval` in `TrayCatApplication.cs`.
- **Cat appearance**: drop your own `cat_0.png` … `cat_4.png` (32×32,
  transparent background) into `Assets/Cat/` to swap the art — no code
  changes needed as long as the frame count stays the same. To use a
  different frame count, also update `FrameCount` in
  `Services/CatIconFactory.cs`.

## Known limitations (kept simple on purpose)

- Fan speed isn't included yet — Windows has no public API for it; it
  typically requires a third-party library like LibreHardwareMonitor. CPU +
  RAM already give a good "system is busy" signal on their own.
- The sprite art is borrowed from RunCat 365 (see `NOTICE.md`) rather than
  original artwork.
