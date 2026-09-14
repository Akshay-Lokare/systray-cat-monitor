# Cat Task Runner

A little cat that lives in your Windows **system tray** (the notification
area next to Wi-Fi, volume, and battery) and runs faster as your CPU or RAM
usage climbs. Inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365).

## Run it

```powershell
# Option 1: use the helper script (stops any old instance first)
.\run.ps1

# Option 2: manual
Stop-Process -Name CatTaskRunner -Force -ErrorAction SilentlyContinue
dotnet run
```

**If `dotnet run` fails with "file is being used by another process":** CatTaskRunner is
already running in the system tray. Right-click the cat → **Exit**, or run
`Stop-Process -Name CatTaskRunner -Force` in PowerShell, then try again.

A cat icon appears in the notification area (bottom-right, near the clock).
**Windows hides new tray icons by default** — click the little `^` arrow
next to the visible icons to find it, then drag it out to pin it
permanently. **Left-click** the cat to toggle a small transparent stats
bubble right above it. Click anywhere else to dismiss it. **Double
right-click** toggles the cat between black and white. Right-click → Exit.

For a full breakdown of every metric, how it's calculated, and how the
project is structured, see [`PROJECT.md`](PROJECT.md).

## How it works

- **`Services/SystemMonitor.cs`** — reads live system metrics directly from
  the Win32 API (plus a couple of BCL helpers), no extra NuGet packages:
  - **CPU %** — `GetSystemTimes`, comparing cumulative idle/kernel/user
    time between two samples. Same method Task Manager's CPU graph uses.
  - **RAM %** — `GlobalMemoryStatusEx`, computed as
    `(Total − Available) / Total`. This matches Task Manager's Memory
    ring exactly (we previously used the coarser `dwMemoryLoad` field,
    which could disagree with Task Manager — fixed).
  - **Committed %** — same API, `(Total − Available) PageFile / Total
    PageFile`. This is virtual memory *commit*, a different (and usually
    lower) number than physical RAM usage — matches Task Manager's
    "Committed" line.
  - **Storage %** — `GetDiskFreeSpaceEx` on the Windows system drive
    (usually `C:`), `(Total − Free) / Total`.
  - **Network** — `NetworkInterface.GetIPStatistics()` (BCL), summing
    bytes sent/received across active adapters and converting the
    running total into a bytes/sec rate between two samples, the same
    delta technique as CPU.
  - **Processes** — `Process.GetProcesses().Length`.
  - **Battery** — `GetSystemPowerStatus` (percent, AC/battery, and
    estimated time remaining, when Windows reports one).
  - **Uptime** — `GetTickCount64`.
- **`Services/CatStateCalculator.cs`** — maps a `SystemStats` reading to a
  `CatState` (`Walk` / `Run` / `Sprint`) using two percentage thresholds
  on the worse of CPU/RAM.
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
- **`StatsForm.cs`** — small transparent, minimalist stats card (left-click
  the tray icon). Three headline metrics with bars (CPU, Memory, Storage),
  secondary stats stacked vertically as plain label/value rows (Committed,
  Processes, network down/up, uptime, battery/power), and a small colored
  badge for the current cat state. Refreshes every second while open, and
  closes as soon as you click anywhere outside it.
- **`Program.cs`** — the entry point. The tray icon is the main UI; the
  stats popup is optional, kept alive by `Application.Run()`.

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

- **Fan speed / GPU % / CPU temperature aren't included.** Windows has no
  public, reliable API for these without extra dependencies (e.g.
  LibreHardwareMonitor) or fragile, hardware-specific Performance Counter
  wrangling (PDH + `\GPU Engine(*)` instances, which don't exist on every
  system and don't map 1:1 to Task Manager's GPU %). Rather than ship a
  number we can't verify is accurate, we left these out — happy to add
  them behind an optional dependency if you want them.
- **Storage** only reports the Windows system drive (usually `C:`), not
  every drive.
- **Network** is a system-wide total, not per-app.
- The sprite art is borrowed from RunCat 365 (see `NOTICE.md`) rather than
  original artwork.
