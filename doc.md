# Systray Cat Monitor — Documentation

A lightweight Windows app that shows a running cat in your system tray. The cat speeds up when your computer is under load, and you can click it to see live system stats.

Inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365).

---

## What does it do?

Instead of opening Task Manager to check if your PC is struggling, you glance at the tray cat:

- **Low load** → cat walks slowly
- **Medium load** → cat runs
- **High load** → cat sprints

Left-click the cat to open a small stats card with CPU, memory, disk, network, and more. Click anywhere outside the card to close it.

---

## Why build it?

- **At-a-glance feedback** — visual cue in the tray, always visible
- **Lightweight** — no background service, no heavy dependencies, minimal RAM use
- **No install** — single `.exe` download from GitHub Releases
- **Native Windows** — uses built-in Win32 APIs, no third-party monitoring libraries

---

## Tech stack

| Layer | Choice | Why |
|-------|--------|-----|
| Language | **C#** | Best fit for Windows desktop + system tray apps |
| UI framework | **Windows Forms** | Simple, low overhead, good tray icon support |
| Target | **.NET 9 (Windows)** | Modern runtime, easy to publish as a single `.exe` |
| System data | **Win32 P/Invoke** | Direct calls to `kernel32.dll` — no extra NuGet packages |
| Network / processes | **.NET BCL** | `NetworkInterface`, `Process` |
| Graphics | **GDI+** | Custom-drawn stats card, sprite → icon conversion |
| Cat art | **Embedded PNG sprites** | From RunCat 365, baked into the `.exe` |

**Dependencies:** none beyond the .NET runtime (or bundled when published self-contained).

---

## How it works (overview)

```
Program.cs
  └── TrayCatApplication.cs     ← tray icon, timers, user input
        ├── SystemMonitor.cs    ← reads CPU, RAM, disk, etc.
        ├── CatStateCalculator  ← decides walk / run / sprint
        ├── CatIconFactory      ← loads & animates cat sprites
        └── StatsForm.cs        ← transparent stats popup
```

### Two timers drive everything

1. **Metrics timer** (every 1 second) — reads system stats, picks cat speed
2. **Animation timer** (continuous) — cycles through 5 sprite frames

The 5 frames never change. Only the **speed** changes — like flipping a flipbook faster. That is what makes walk, run, and sprint look different.

### Cat speed logic

The app uses whichever is higher: **CPU %** or **Memory %**.

| Combined load | Cat state | Frame interval |
|---------------|-----------|----------------|
| Below 35% | Walking | 260 ms |
| 35% – 69% | Running | 130 ms |
| 70% and above | Sprinting | 65 ms |

Lower interval = faster animation.

---

## Project structure

| File / folder | Purpose |
|---------------|---------|
| `Program.cs` | Entry point; starts the tray app |
| `TrayCatApplication.cs` | `NotifyIcon`, timers, click handling |
| `StatsForm.cs` | Stats popup UI (custom-drawn card) |
| `Services/SystemMonitor.cs` | Collects all system metrics |
| `Services/CatStateCalculator.cs` | Maps load → Walk / Run / Sprint |
| `Services/CatIconFactory.cs` | Loads sprites, black/white toggle |
| `Services/ByteFormatter.cs` | Formats bytes, durations, network speed |
| `Services/NativeMethods.cs` | Win32 P/Invoke declarations |
| `Models/SystemStats.cs` | Data record for one metrics snapshot |
| `Models/CatState.cs` | Enum: Walk, Run, Sprint |
| `Assets/Cat/*.png` | 5 animation frames (RunCat 365 art) |
| `CatTaskRunner.csproj` | Project config; `<Version>` for the card label |

---

## Stats card — what each metric means

All values refresh every **1 second** while the app is running.

> **New to this?** Jump to **[What's good vs. busy?](#whats-good-vs-busy-plain-english-guide)** for a simple cheat sheet before reading the details below.

### Primary metrics (with progress bars)

#### CPU
**What it is:** How busy your processor is right now.

**Plain English:** If CPU is at 80%, your CPU is working hard — apps are computing, rendering, or waiting on heavy tasks.

**Is this okay?**
| Range | What it feels like |
|-------|--------------------|
| **0 – 30%** | Relaxed. Your PC has plenty of room. |
| **30 – 70%** | Normal busy — browsing, streaming, or a few apps open. Nothing to worry about. |
| **70 – 90%** | Working hard. Fine during gaming or video editing, but if it stays here while doing nothing, something may be stuck. |
| **90 – 100%** | Maxed out. The PC will feel slow or hot. Close heavy apps or check Task Manager for what's using CPU. |

**How we measure it:** Windows API `GetSystemTimes` — compare idle time vs. busy time between two samples. Same approach as Task Manager's CPU graph.

---

#### Memory
**What it is:** How much of your **physical RAM** is in use.

**Plain English:** RAM is your computer's short-term workspace. High memory usage means less room for new apps; Windows may start using the page file (slower).

**Is this okay?**
| Range | What it feels like |
|-------|--------------------|
| **0 – 50%** | Comfortable. Lots of free RAM. |
| **50 – 75%** | Normal for everyday use with several apps open. |
| **75 – 90%** | Getting tight. Close tabs or apps you are not using if things feel slow. |
| **90 – 100%** | Very full. Windows may slow down or freeze. Restart or close programs. |

**How we measure it:** `(Total RAM − Available RAM) / Total RAM × 100` via `GlobalMemoryStatusEx`. Matches Task Manager's Memory ring.

> **Note:** This is **not** the same as "Committed" (see below).

---

#### Storage
**What it is:** How full your **Windows system drive** is (usually `C:`).

**Plain English:** If Storage is at 90%, your main drive is nearly full. You may need to free space for updates and new files.

**Is this okay?**
| Range | What it feels like |
|-------|--------------------|
| **0 – 70%** | Plenty of space. No action needed. |
| **70 – 85%** | Getting fuller. Good time to delete old files or empty Recycle Bin. |
| **85 – 95%** | Low space. Windows updates and new installs may fail. Free up space soon. |
| **95 – 100%** | Critical. Your PC needs free space to work properly. Delete or move files now. |

**How we measure it:** `(Total − Free) / Total × 100` on the system drive via `GetDiskFreeSpaceEx`.

> Only the system drive is tracked, not every disk.

---

### Secondary metrics (numbers only)

#### Committed
**What it is:** How much **virtual memory** Windows has promised to apps (RAM + page file reservations).

**Plain English:** A higher number than Memory % is normal. It reflects what the OS and apps have *reserved*, not just what's physically in RAM. Matches Task Manager's "Committed" line.

**Is this okay?**
| Range | What it feels like |
|-------|--------------------|
| **Below Memory %** | Unusual but fine — Memory is the number to watch first. |
| **Similar to Memory %** | Normal. |
| **Much higher than Memory %** | Often still fine — Windows reserves extra headroom. Worry only if the PC feels slow *and* Memory is also high. |
| **Consistently very high + PC slow** | Apps may be asking for more memory than you have. Close programs or add more RAM. |

**How we measure it:** `(Total page file − Available page file) / Total page file × 100`.

---

#### Processes
**What it is:** Count of programs and background tasks currently running.

**Plain English:** A rough sense of how "busy" the system is in terms of running software.

**Is this okay?**
| Count | What it feels like |
|-------|--------------------|
| **Under 150** | Light. Few things running in the background. |
| **150 – 250** | Normal for a typical Windows desktop. |
| **250 – 400** | Busy but often fine on a modern PC with enough RAM. |
| **400+** | Very busy. Not always a problem, but if the PC feels slow, try closing apps you do not need. |

---

#### Down / Up
**What it is:** Current **download** and **upload** speed across all active network adapters.

**Plain English:** How fast data is moving in and out of your PC right now (Wi-Fi, Ethernet, etc.). Shown as KB/s or MB/s.

**Is this okay?**
| What you see | What it usually means |
|--------------|----------------------|
| **0 KB/s (idle)** | Normal when you are not downloading, streaming, or syncing. |
| **Low (under 1 MB/s)** | Light use — web browsing, messages, small downloads. |
| **Medium (1 – 50 MB/s)** | Active use — streaming video, downloading files, cloud sync. Expected during those tasks. |
| **High (50+ MB/s)** | Heavy use — large downloads, game updates, backups. Fine if you started something big. |
| **High when you did nothing** | Something may be downloading in the background (updates, cloud sync, etc.). Check your apps if unexpected. |

There is no single "bad" number — it depends on what you are doing. **Up** (upload) is usually lower than **Down** unless you are on a video call or uploading files.

**How we measure it:** Sum bytes sent/received on active interfaces, convert to a per-second rate between samples.

> System-wide total only — not per-app.

---

#### Uptime
**What it is:** Time since Windows last booted.

**Plain English:** "2d 4h" means the PC has been on for 2 days and 4 hours without a restart.

**Is this okay?**
| Uptime | What it feels like |
|--------|--------------------|
| **Hours to a few days** | Normal. No concern. |
| **1 – 2 weeks** | Still fine for most people. |
| **Several weeks+** | Not harmful, but an occasional restart helps Windows install updates and clear temporary glitches. Restart if things feel "off." |

---

#### Battery / Power
**What it is:** Battery level on laptops, or "Plugged in" on desktops.

**Plain English:** On battery, shows remaining charge %. When charging, shows % with a ⚡ symbol.

**Is this okay? (laptops)**
| Level | What it feels like |
|-------|--------------------|
| **80 – 100%** | Healthy. Plugged in or fully charged. |
| **40 – 80%** | Fine for normal use on battery. |
| **20 – 40%** | Getting low. Good time to plug in if you can. |
| **Under 20%** | Low battery. Save your work and charge soon. |
| **Under 10%** | Critical. Plug in immediately or the PC may shut down. |

On a desktop without a battery, **"Plugged in"** is always shown — that is normal.

---

### Footer

- **"The cat is walking / running / sprinting"** — current animation state (colored text)
- **Version number** (e.g. `v1.0.0`) — from `CatTaskRunner.csproj`, bottom-right of the card

---

## What's good vs. busy? (plain English guide)

A quick cheat sheet if you just want to know **"should I worry?"**

| Metric | You're fine | Getting busy | Time to act |
|--------|-----------|--------------|-------------|
| **CPU** | Under 70% for normal tasks | 70 – 90% for a while | Stuck at 90%+ while idle |
| **Memory** | Under 75% | 75 – 90% | Over 90% or PC feels slow |
| **Storage** | Under 70% full | 70 – 85% full | Over 85% full |
| **Committed** | PC feels fast | High but Memory is okay | High *and* PC feels slow |
| **Processes** | Under 250 | 250 – 400 | 400+ and PC feels slow |
| **Network** | Matches what you're doing | High during downloads | High when you did nothing |
| **Uptime** | Days | Weeks | Glitchy? Try a restart |
| **Battery** | Over 40% | 20 – 40% | Under 20% |

### What about the cat?

The cat is a fun summary of CPU + Memory load:

| Cat | Means |
|-----|-------|
| **Walking** | Your PC is relaxed (load below 35%). |
| **Running** | Moderately busy (35 – 69%). Normal during regular use. |
| **Sprinting** | Working hard (70%+). Fine for short bursts; if the cat sprints all day while idle, check what's using resources. |

**Rule of thumb:** If the numbers look high *but the PC feels fine*, you usually do not need to do anything. Worry when **high numbers + slow, hot, or laggy behavior** happen together.

## Memory vs. Committed — why both?

| | Memory | Committed |
|---|--------|-----------|
| **Measures** | Physical RAM in use | Virtual memory promised to apps |
| **Usually** | Lower | Equal or higher |
| **Task Manager** | Memory ring | "Committed" line |
| **Think of it as** | "How full is my RAM?" | "How much has Windows reserved overall?" |

Both are useful. Memory tells you about RAM pressure; Committed tells you about overall memory commitment including the page file.

---

## Features in detail

### Click-outside to dismiss
A global low-level mouse hook detects clicks anywhere on screen. If the click is outside the visible card shape, the popup closes.

### Black / white cat toggle
Double right-click the tray icon. At startup, both color variants are pre-generated (RGB inversion of sprite pixels) and cached for instant switching.

### Accurate metrics
Formulas are chosen to match **Task Manager** where possible, so numbers feel trustworthy.

---

## What is NOT included (and why)

| Missing | Reason |
|---------|--------|
| GPU usage | No reliable, dependency-free API on all Windows hardware |
| CPU temperature | Needs hardware-specific drivers or third-party libs |
| Fan speed | No standard public Windows API |
| Per-app network | Would need deep packet inspection; kept simple |
| All disk drives | Only system drive (`C:`) for now |

These can be added later behind optional dependencies if needed.

---

## Building & publishing

### Run locally
```powershell
.\run.ps1
```

### Publish a downloadable `.exe`
```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish/win-x64
```

Upload `publish/win-x64/CatTaskRunner.exe` to GitHub Releases.

### Bump version
Edit `CatTaskRunner.csproj`:
```xml
<Version>1.0.1</Version>
```
The stats card footer updates automatically on rebuild.

---

## Customization

| What | Where | Default |
|------|-------|---------|
| Run threshold | `CatStateCalculator.RunThreshold` | 35% |
| Sprint threshold | `CatStateCalculator.SprintThreshold` | 70% |
| Metrics poll rate | `TrayCatApplication.MetricsInterval` | 1 s |
| Walk / Run / Sprint speed | `TrayCatApplication.AnimationIntervalMs()` | 260 / 130 / 65 ms |
| Progress bar color | `StatsForm.Accent` | Turquoise |
| Cat sprites | `Assets/Cat/cat_0.png` … `cat_4.png` | 32×32 PNG |

Replace the PNG files to swap cat art (keep 5 frames and update `CatIconFactory.FrameCount` if the count changes).

---

## License & attribution

Cat sprite art is from [RunCat 365](https://github.com/runcat-dev/RunCat365), licensed under Apache-2.0. See [NOTICE.md](NOTICE.md).
