using System.Drawing;
using System.Windows.Forms;
using CatTaskRunner.Models;
using CatTaskRunner.Services;

namespace CatTaskRunner;

/// <summary>
/// Owns the system tray icon and the two independent timers that drive it:
///
///   1. <c>_metricsTimer</c> - every second, reads CPU/RAM and decides
///      whether the cat should be walking, running, or sprinting.
///   2. <c>_animationTimer</c> - cycles through the running-cat sprite
///      frames on a loop, forever. Its interval (how fast it ticks) is the
///      only thing that changes when the state changes - that's what makes
///      the same frames look like a slow walk vs. a fast sprint.
///
/// There is no visible window; the tray icon is the entire UI.
/// </summary>
public sealed class TrayCatApplication : IDisposable
{
    private static readonly TimeSpan MetricsInterval = TimeSpan.FromSeconds(1);

    private readonly SystemMonitor _systemMonitor = new();
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _metricsTimer;
    private readonly System.Windows.Forms.Timer _animationTimer;

    private CatState _currentState = CatState.Walk;
    private int _frameIndex;

    public TrayCatApplication()
    {
        _trayIcon = new NotifyIcon
        {
            Icon = CatIconFactory.GetFrame(0),
            Text = "Cat Task Runner - starting up...",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };

        _metricsTimer = new System.Windows.Forms.Timer { Interval = (int)MetricsInterval.TotalMilliseconds };
        _metricsTimer.Tick += (_, _) => RefreshLoad();

        _animationTimer = new System.Windows.Forms.Timer { Interval = AnimationIntervalMs(CatState.Walk) };
        _animationTimer.Tick += (_, _) => AdvanceFrame();

        _metricsTimer.Start();
        _animationTimer.Start();

        // Don't wait a full second for the first reading.
        RefreshLoad();
    }

    private static ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Exit", null, (_, _) => Application.Exit());
        return menu;
    }

    /// <summary>Reads CPU/RAM, updates the tooltip, and switches gait speed if the state changed.</summary>
    private void RefreshLoad()
    {
        SystemLoad load = _systemMonitor.GetCurrentLoad();
        CatState newState = CatStateCalculator.FromLoad(load);

        _trayIcon.Text = $"Cat Task Runner\nCPU {load.CpuPercent:F0}%  RAM {load.RamPercent:F0}%  \u2022 {newState}";

        if (newState != _currentState)
        {
            _currentState = newState;
            _animationTimer.Interval = AnimationIntervalMs(_currentState);
        }
    }

    /// <summary>Moves to the next sprite frame and repaints the tray icon.</summary>
    private void AdvanceFrame()
    {
        _frameIndex = (_frameIndex + 1) % CatIconFactory.FrameCount;
        // Frames are pre-loaded, cached singletons (see CatIconFactory) -
        // there's nothing to dispose here, we're just swapping which
        // shared icon the tray icon currently points at.
        _trayIcon.Icon = CatIconFactory.GetFrame(_frameIndex);
    }

    /// <summary>How many milliseconds each frame stays on screen for a given state (lower = faster gait).</summary>
    private static int AnimationIntervalMs(CatState state) => state switch
    {
        CatState.Run => 130,
        CatState.Sprint => 65,
        _ => 260
    };

    public void Dispose()
    {
        _metricsTimer.Stop();
        _animationTimer.Stop();
        _metricsTimer.Dispose();
        _animationTimer.Dispose();

        // Don't dispose _trayIcon.Icon here - it's one of the shared,
        // cached frames from CatIconFactory, not something this class owns.
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
