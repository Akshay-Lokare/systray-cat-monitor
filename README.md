# MeowMeter

**v2.1.0** — A small cat in your Windows system tray that runs faster when your PC is busy. Inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365).

---

## Download

1. Go to **[Releases](https://github.com/Akshay-Lokare/systray-cat-monitor/releases)**
2. Download `MeowMeter.exe`
3. Run it — no install needed

> Windows may show a SmartScreen warning for unsigned apps. Click **More info** → **Run anyway**.

---

## Run from source

Requires [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
.\run.ps1
```

Or manually:

```powershell
Stop-Process -Name MeowMeter -Force -ErrorAction SilentlyContinue
dotnet run
```

---

## Controls

| Action | What happens |
|--------|--------------|
| **Left-click** the cat | Open / close the **stats** card |
| **Click outside** the stats card | Close the card |
| **Right-click** the cat | Menu: **Show Stats**, **Show Apps**, **Exit** |
| **Double right-click** the cat | Toggle black ↔ white cat |

**Can't find the cat?** Click the `^` arrow near the clock and drag the cat icon out to pin it.

---

## What you'll see

### Tray

- Animated cat icon — **walk** → **run** → **sprint** based on CPU and memory load.

### Stats card (left-click or **Show Stats**)

- Dark-themed popup above the tray with CPU, memory, storage (bars), plus committed memory, processes, network, uptime, battery/power when available.
- Footer: “The cat is walking/running/sprinting” and version **v2.1.0** (from `MeowMeter.csproj`).
- Sans-serif typography (Segoe UI), labels brighter than values.

### Apps window (**Show Apps**)

- Dark-themed, resizable window at the top of the screen.
- **Three usage wheels** for system **CPU**, **memory**, and **storage** (smooth animation in **Live** mode).
- Table of **top 20 processes**: application name, **CPU %**, **memory** (working set), **private** RAM (that app’s own usage).
- **Live** — updates about every second; numbers ease smoothly instead of jumping.
- **Every 10s** — refreshes every 10 seconds (lighter on the system).

---

## What's new in v2.1.0

- **Custom app icon** — heart + cat artwork on the `.exe`, Show Apps title bar, and taskbar.
- **Show Apps** window title is **MeowMeter** (no “— Apps” suffix); proper taskbar entry with icon.

## What's new in v2.0.0

- **Show Apps** — per-process CPU and memory with system summary and refresh modes.
- **Dark UI** for stats and apps windows; redesigned apps summary (wheels instead of bars).
- **Smoother Live refresh** for apps (background process sampling, less flicker).

---

## Learn more

How metrics are read from Windows, project layout, and customization: **[doc.md](doc.md)**.

---

## License

Cat sprite art from [RunCat 365](https://github.com/runcat-dev/RunCat365) (Apache-2.0). See [NOTICE.md](NOTICE.md).