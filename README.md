# Systray Cat Monitor

A small cat that lives in your Windows system tray and runs faster when your PC is busy. Inspired by [RunCat 365](https://github.com/runcat-dev/RunCat365).

---

## Download

1. Go to **[Releases](https://github.com/Akshay-Lokare/systray-cat-monitor/releases)**
2. Download `CatTaskRunner.exe`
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
Stop-Process -Name CatTaskRunner -Force -ErrorAction SilentlyContinue
dotnet run
```

---

## Controls

| Action | What happens |
|--------|--------------|
| **Left-click** the cat | Open / close the stats card |
| **Click outside** the card | Close the card |
| **Right-click** the cat | Menu (Show Stats, Exit) |
| **Double right-click** the cat | Toggle black ↔ white cat |

**Can't find the cat?** Click the `^` arrow near the clock and drag the cat icon out to pin it.

---

## What you'll see

- **Tray icon** — animated cat; speed reflects system load (walk → run → sprint)
- **Stats card** — CPU, Memory, Storage, and more when you left-click the cat

---

## Learn more

For a full explanation of how it works, what each stat means, the tech stack, and how to customize it, see **[doc.md](doc.md)**.

## License

Cat sprite art from [RunCat 365](https://github.com/runcat-dev/RunCat365) (Apache-2.0). See [NOTICE.md](NOTICE.md).
