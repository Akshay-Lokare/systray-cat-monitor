# Cat Task Runner — Project Guide

A Windows system tray app inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365). A small animated cat lives in the notification area (next to Wi-Fi, volume, and battery). It runs faster when your system is under load, and you can click it to see live resource usage.

---

## What it does

| Action | Result |
|--------|--------|
| **Left-click** the tray cat | Opens/closes a transparent stats popup above the icon |
| **Right-click** the tray cat | Shows a context menu (Show Stats, Exit) |
| **Double right-click** the tray cat | Toggles the cat between **black** and **white** |
| Click outside the stats popup | Closes the popup |

The cat has three animation speeds (**Walk**, **Run**, **Sprint**) driven by how busy your CPU and RAM are. The same 5 sprite frames always play — only the speed changes, like flipping a flipbook faster.

---

## Architecture

```
Program.cs
  └── TrayCatApplication.cs       ← tray icon, timers, input handling
        ├── SystemMonitor.cs      ← reads all metrics from Win32 / BCL
        ├── CatStateCalculator.cs ← maps load → Walk / Run / Sprint
        ├── CatIconFactory.cs     ← loads & caches cat sprite icons
        └── StatsForm.cs          ← transparent stats popup UI
```

### Key files

| File | Role |
|------|------|
| `TrayCatApplication.cs` | Owns the `NotifyIcon`, animation timer, metrics timer, and user input |
| `Services/SystemMonitor.cs` | Collects raw system data via Win32 P/Invoke and .NET BCL |
| `Services/CatStateCalculator.cs` | Converts CPU/RAM load into a cat gait state |
| `Services/CatIconFactory.cs` | Loads embedded PNG sprites, caches icons, supports black/white toggle |
| `StatsForm.cs` | Custom-drawn stats card with progress bars and text rows |
| `Models/SystemStats.cs` | Data record holding one snapshot of all metrics |
| `Models/CatState.cs` | Enum: `Walk`, `Run`, `Sprint` |
| `Assets/Cat/cat_0.png` … `cat_4.png` | RunCat 365 sprite frames (Apache-2.0, see `NOTICE.md`) |

---

## System parameters

All metrics are read every **1 second** while the app is running (and while the stats popup is open).

### Primary metrics (shown with progress bars)

These appear at the top of the stats popup with a turquoise bar showing the percentage.

| Parameter | What it means | How it's calculated | Matches Task Manager? |
|-----------|---------------|---------------------|----------------------|
| **CPU** | How busy the processor is right now | `GetSystemTimes` — compares idle vs. kernel+user time between two samples | Yes (CPU graph) |
| **Memory** | How much physical RAM is in use | `(TotalPhysical − AvailablePhysical) / TotalPhysical × 100` via `GlobalMemoryStatusEx` | Yes (Memory ring) |
| **Storage** | How full the system drive is | `(Total − Free) / Total × 100` on the Windows system drive (usually `C:`) via `GetDiskFreeSpaceEx` | Yes (for that drive) |

### Secondary metrics (shown as label + value)

These appear below a divider as plain numbers — no progress bars.

| Parameter | What it means | How it's calculated |
|-----------|---------------|---------------------|
| **Committed** | Virtual memory committed by the OS and apps | `(TotalPageFile − AvailablePageFile) / TotalPageFile × 100` | Yes (Task Manager "Committed") |
| **Processes** | Number of running processes | `Process.GetProcesses().Length` |
| **Down** | Current download speed (all active adapters) | Sum of `BytesReceived` across active NICs, converted to bytes/sec between samples |
| **Up** | Current upload speed (all active adapters) | Sum of `BytesSent` across active NICs, converted to bytes/sec between samples |
| **Uptime** | Time since Windows last booted | `GetTickCount64` converted to a duration |
| **Battery** | Battery charge level (laptops only) | `GetSystemPowerStatus` — shows `%` and ⚡ when plugged in |
| **Power** | Shown on desktops without a battery | Displays "Plugged in" |

### Cat state (footer badge)

| State | When it activates | Animation speed |
|-------|-------------------|-----------------|
| **Walk** | Combined load below 35% | 260 ms per frame |
| **Run** | Combined load 35%–69% | 130 ms per frame |
| **Sprint** | Combined load 70% or above | 65 ms per frame |

**Combined load** = `max(CPU%, Memory%)`. The cat reacts to whichever resource is more stressed.

Thresholds are defined in `Services/CatStateCalculator.cs`:
- `RunThreshold = 35`
- `SprintThreshold = 70`

---

## Important distinctions

### Memory vs. Committed

These are **different numbers** and both are intentional:

- **Memory (RAM %)** — physical RAM currently in use. This is what most people think of as "RAM usage."
- **Committed %** — virtual memory commit (RAM + page file reservations). Usually higher than RAM % and matches Task Manager's "Committed" line, not the Memory ring.

### Why some metrics are missing

| Not included | Reason |
|--------------|--------|
| GPU usage | No reliable dependency-free Windows API that matches Task Manager on all hardware |
| CPU temperature | Requires hardware-specific drivers or third-party libraries |
| Fan speed | Same — no standard public API |
| Per-app network | Would need process-level packet inspection; kept system-wide for simplicity |
| All disk drives | Only the Windows system drive (`C:`) is tracked |

---

## Cat animation

- **5 sprite frames** (`cat_0.png` … `cat_4.png`) form one full running stride.
- Frames are embedded in the `.exe` as resources — no external files needed at runtime.
- Both **black** (original) and **white** (color-inverted) variants are pre-generated at startup and cached.
- **Double right-click** toggles between them instantly.

Animation interval per state (in `TrayCatApplication.AnimationIntervalMs`):

```
Walk   → 260 ms/frame
Run    → 130 ms/frame
Sprint →  65 ms/frame
```

Lower interval = faster-looking run.

---

## Color toggle (black ↔ white)

Double right-click the tray cat to swap between the default black sprite and an inverted white version.

Implementation:
1. At startup, `CatIconFactory` loads all 5 PNG frames twice — original and RGB-inverted (non-transparent pixels only).
2. `CatIconFactory.ToggleColor()` switches which cached set is active.
3. The animation timer keeps running; only the icon pixels change.

Single right-click still opens the context menu (with a short delay so double-clicks can be detected).

---

## Running & developing

```powershell
# Run (stop any existing instance first if you get a file-lock error)
Stop-Process -Name CatTaskRunner -Force -ErrorAction SilentlyContinue
dotnet run

# Build only
dotnet build
```

**File-lock error:** If `dotnet run` fails with "file is being used by another process", CatTaskRunner is already running in the tray. Exit it from the right-click menu or use `Stop-Process` above.

**Finding the tray icon:** Windows hides new tray icons by default. Click the `^` arrow near the clock, find the cat, and drag it out to pin it.

---

## Tuning

| What | Where | Default |
|------|-------|---------|
| Run threshold | `CatStateCalculator.RunThreshold` | 35% |
| Sprint threshold | `CatStateCalculator.SprintThreshold` | 70% |
| Metrics poll rate | `TrayCatApplication.MetricsInterval` | 1 second |
| Walk frame speed | `TrayCatApplication.AnimationIntervalMs(Walk)` | 260 ms |
| Run frame speed | `AnimationIntervalMs(Run)` | 130 ms |
| Sprint frame speed | `AnimationIntervalMs(Sprint)` | 65 ms |
| Cat sprites | `Assets/Cat/cat_0.png` … `cat_4.png` | 32×32 PNG, transparent background |
| Accent color (stats bars) | `StatsForm.Accent` | Turquoise `rgb(72, 209, 196)` |

To swap cat art: replace the PNG files in `Assets/Cat/` (keep the same names and count of 5 frames).

---

## License & attribution

Cat sprite art is from [RunCat 365](https://github.com/runcat-dev/RunCat365) (Apache-2.0). See `NOTICE.md` for the full attribution.
