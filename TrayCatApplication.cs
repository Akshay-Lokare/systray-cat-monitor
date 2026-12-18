using System.Drawing;
using System.Windows.Forms;
using MeowMeter.Models;
using MeowMeter.Services;

namespace MeowMeter;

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
/// Left-clicking the tray icon opens a small stats popup. Right-click shows
/// a context menu with the same option plus Exit. Double right-click toggles
/// the cat between black and white.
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
    private StatsForm? _statsForm;
    private AppsForm? _appsForm;
    private readonly ContextMenuStrip _contextMenu;
    private DateTime _lastRightClick = DateTime.MinValue;
    private bool _suppressNextTrayLeftClick;
    private bool _cancelNextContextMenu;

    /// <summary>Raised when the user chooses Exit from the tray menu.</summary>
    public event EventHandler? ShutdownRequested;

    public TrayCatApplication()
    {
        _contextMenu = BuildContextMenu();
        _contextMenu.Opening += (_, e) =>
        {
            if (_cancelNextContextMenu)
            {
                e.Cancel = true;
                _cancelNextContextMenu = false;
            }
        };

        _trayIcon = new NotifyIcon
        {
            Icon = CatIconFactory.GetFrame(0),
            Text = "MeowMeter - starting up...",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _trayIcon.MouseClick += OnTrayIconMouseClick;

        _metricsTimer = new System.Windows.Forms.Timer { Interval = (int)MetricsInterval.TotalMilliseconds };
        _metricsTimer.Tick += (_, _) => RefreshLoad();

        _animationTimer = new System.Windows.Forms.Timer { Interval = AnimationIntervalMs(CatState.Walk) };
        _animationTimer.Tick += (_, _) => AdvanceFrame();

        _metricsTimer.Start();
        _animationTimer.Start();

        // Don't wait a full second for the first reading.
        RefreshLoad();
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show Stats", null, (_, _) => ShowStatsWindow());
        menu.Items.Add("Show Apps", null, (_, _) => ToggleAppsWindow());
        menu.Items.Add("Exit", null, (_, _) => BeginShutdown());
        return menu;
    }

    /// <summary>
    /// Defers shutdown until after the context menu finishes closing.
    /// Calling shutdown directly from a menu click handler often fails.
    /// </summary>
    private void BeginShutdown()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 100 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            RequestShutdown();
        };
        timer.Start();
    }

    /// <summary>Closes open UI and ends the application message loop.</summary>
    private void RequestShutdown()
    {
        if (_statsForm is { IsDisposed: false })
        {
            _statsForm.Close();
            _statsForm.Dispose();
            _statsForm = null;
        }

        if (_appsForm is { IsDisposed: false })
        {
            _appsForm.Close();
            _appsForm.Dispose();
            _appsForm = null;
        }

        _trayIcon.Visible = false;
        ShutdownRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Left-click toggles the stats bubble. Double right-click toggles cat
    /// color; single right-click shows the tray context menu.
    /// </summary>
    private void OnTrayIconMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (_suppressNextTrayLeftClick)
            {
                _suppressNextTrayLeftClick = false;
                return;
            }

            ToggleStatsWindow(Cursor.Position);
            return;
        }

        if (e.Button != MouseButtons.Right)
        {
            return;
        }

        DateTime now = DateTime.UtcNow;
        if ((now - _lastRightClick).TotalMilliseconds <= SystemInformation.DoubleClickTime)
        {
            _cancelNextContextMenu = true;
            _contextMenu.Close();
            CatIconFactory.ToggleColor();
            _trayIcon.Icon = CatIconFactory.GetFrame(_frameIndex);
            _lastRightClick = DateTime.MinValue;
            return;
        }

        _lastRightClick = now;
    }

    /// <summary>Opens or closes the stats bubble anchored to where the user clicked.</summary>
    private void ToggleStatsWindow(Point anchor)
    {
        if (_statsForm is { IsDisposed: false, Visible: true })
        {
            _statsForm.Close();
            return;
        }

        _statsForm?.Dispose();
        _statsForm = new StatsForm(_systemMonitor, anchor);
        _statsForm.DismissedByOutsideClick += () => _suppressNextTrayLeftClick = true;
        _statsForm.FormClosed += (_, _) => _statsForm = null;
        _statsForm.Show();
    }

    private void ShowStatsWindow() => ToggleStatsWindow(Cursor.Position);

    private void ToggleAppsWindow()
    {
        if (_appsForm is { IsDisposed: false, Visible: true })
        {
            _appsForm.Close();
            return;
        }

        _appsForm?.Dispose();
        _appsForm = new AppsForm(_systemMonitor);
        _appsForm.FormClosed += (_, _) => _appsForm = null;
        _appsForm.Show();
    }

    /// <summary>Reads CPU/RAM, updates the tooltip, and switches gait speed if the state changed.</summary>
    private void RefreshLoad()
    {
        SystemStats stats = _systemMonitor.GetCurrentStats();
        CatState newState = CatStateCalculator.FromLoad(stats);

        _trayIcon.Text =
            $"MeowMeter\n" +
            $"CPU {stats.CpuPercent:F0}%  RAM {stats.RamPercent:F0}%  Disk {stats.DiskPercent:F0}%\n" +
            $"{newState}";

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
        _contextMenu.Dispose();

        _statsForm?.Close();
        _statsForm?.Dispose();

        _appsForm?.Close();
        _appsForm?.Dispose();

        // Don't dispose _trayIcon.Icon here - it's one of the shared,
        // cached frames from CatIconFactory, not something this class owns.
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }
}
