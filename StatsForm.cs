using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MeowMeter.Models;
using MeowMeter.Services;

namespace MeowMeter;

/// <summary>
/// A small, borderless stats card that pops up above the tray cat.
/// Dismisses when the user clicks anywhere outside the card. Deliberately
/// minimalist: one accent color, plain rows, no borders around individual
/// stats - just consistent spacing and typography.
/// </summary>
public sealed class StatsForm : Form
{
    private const int TailHeight = 12;
    private const int CardMargin = 6;
    private const int InnerPadding = 16;

    private const string UiFontFamily = "Segoe UI";

    private static readonly Color TextPrimary = Color.FromArgb(255, 218, 221, 228);
    private static readonly Color TextSecondary = Color.FromArgb(255, 124, 130, 142);
    private static readonly Color TrackColor = Color.FromArgb(255, 48, 52, 62);
    private static readonly Color DividerColor = Color.FromArgb(255, 42, 46, 54);
    private static readonly Color VersionColor = Color.FromArgb(255, 102, 108, 120);
    private static readonly Color CardFill = Color.FromArgb(255, 28, 30, 36);
    private static readonly Color CpuBar = Color.FromArgb(255, 224, 122, 95);
    private static readonly Color MemoryBar = Color.FromArgb(255, 91, 143, 239);
    private static readonly Color StorageBar = Color.FromArgb(255, 107, 163, 104);
    private static readonly Color AccentTitle = Color.FromArgb(255, 91, 122, 214);

    private static readonly string VersionText = FormatVersion(
        Assembly.GetExecutingAssembly().GetName().Version);

    private readonly SystemMonitor _systemMonitor;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly ClickOutsideDismissFilter _dismissFilter;
    private readonly Point _anchor;

    private SystemStats _stats;
    private CatState _state;

    /// <summary>Fired when the popup closes because the user clicked outside it.</summary>
    public event Action? DismissedByOutsideClick;

    public StatsForm(SystemMonitor systemMonitor, Point anchor)
    {
        _systemMonitor = systemMonitor;
        _anchor = anchor;
        _dismissFilter = new ClickOutsideDismissFilter(this);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(240, 370);
        BackColor = Color.Black;
        TransparencyKey = Color.Black;
        DoubleBuffered = true;

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _refreshTimer.Tick += (_, _) => { RefreshStats(); Invalidate(); };

        RefreshStats();

        Shown += (_, _) =>
        {
            PositionAboveAnchor();
            ApplyClickableRegion();
            RefreshStats();
            _refreshTimer.Start();
            _dismissFilter.Enable(afterDelayMs: 150);
        };

        FormClosed += (_, _) =>
        {
            _refreshTimer.Stop();
            _dismissFilter.Dispose();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x00000080;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    private void PositionAboveAnchor()
    {
        Screen screen = Screen.FromPoint(_anchor);
        Rectangle area = screen.WorkingArea;

        int x = _anchor.X - Width / 2;
        int y = _anchor.Y - Height - 6;

        x = Math.Clamp(x, area.Left + 4, area.Right - Width - 4);
        y = Math.Clamp(y, area.Top + 4, area.Bottom - Height - 4);

        Location = new Point(x, y);
    }

    /// <summary>
    /// Limits mouse hits to the painted card + tail so transparent margins
    /// don't block clicks meant for windows underneath.
    /// </summary>
    private void ApplyClickableRegion()
    {
        using GraphicsPath path = CreateVisibleContentPath();
        Region?.Dispose();
        Region = new Region(path);
    }

    /// <summary>True when a screen-coordinate click landed on the card or tail.</summary>
    internal bool IsClickOnVisibleContent(Point screenPoint)
    {
        Point client = PointToClient(screenPoint);
        using GraphicsPath path = CreateVisibleContentPath();
        return path.IsVisible(client);
    }

    private GraphicsPath CreateVisibleContentPath()
    {
        var card = new Rectangle(CardMargin, 0, Width - CardMargin * 2, Height - TailHeight - 2);
        GraphicsPath path = RoundedRect(card, 16);

        int cx = Width / 2;
        int top = card.Bottom - 1;
        path.AddPolygon([
            new Point(cx - 8, top),
            new Point(cx + 8, top),
            new Point(cx, top + TailHeight)
        ]);

        return path;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        // Transparent padding inside the form window should dismiss too.
        if (!IsClickOnVisibleContent(PointToScreen(e.Location)))
        {
            Close();
            return;
        }

        base.OnMouseDown(e);
    }

    private void RefreshStats()
    {
        _stats = _systemMonitor.GetCurrentStats();
        _state = CatStateCalculator.FromLoad(_stats);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var card = new Rectangle(CardMargin, 0, Width - CardMargin * 2, Height - TailHeight - 2);
        DrawShadow(g, card);
        DrawCard(g, card);
        DrawTail(g, card);

        using var labelFont = new Font(UiFontFamily, 8.25f, FontStyle.Regular);
        using var valueFont = new Font(UiFontFamily, 8.25f, FontStyle.Regular);
        using var versionFont = new Font(UiFontFamily, 6.75f, FontStyle.Regular);
        using var dividerPen = new Pen(DividerColor, 1f);
        using var labelBrush = new SolidBrush(TextPrimary);
        using var valueBrush = new SolidBrush(TextSecondary);
        using var versionBrush = new SolidBrush(VersionColor);

        int x = card.X + InnerPadding;
        int y = card.Y + InnerPadding;
        int innerWidth = card.Width - InnerPadding * 2;

        // Primary metrics: percentage rows with progress bars.
        y = DrawBarRow(g, "CPU", _stats.CpuPercent, x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush, CpuBar);
        y = DrawBarRow(g, "Memory", _stats.RamPercent, x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush, MemoryBar);
        y = DrawBarRow(g, "Storage", _stats.DiskPercent, x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush, StorageBar);

        y += 4;
        g.DrawLine(dividerPen, x, y, x + innerWidth, y);
        y += 18;

        // Secondary metrics: label/value only, stacked vertically.
        y = DrawTextRow(g, "Committed", $"{_stats.CommitPercent:F0}%", x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);
        y = DrawTextRow(g, "Processes", _stats.ProcessCount.ToString(), x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);
        y = DrawTextRow(g, "Down", ByteFormatter.FormatRate(_stats.NetworkDownBytesPerSec), x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);
        y = DrawTextRow(g, "Up", ByteFormatter.FormatRate(_stats.NetworkUpBytesPerSec), x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);
        y = DrawTextRow(g, "Uptime", ByteFormatter.FormatDuration(_stats.Uptime), x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);

        var (powerLabel, powerValue) = FormatPower(_stats);
        y = DrawTextRow(g, powerLabel, powerValue, x, y, innerWidth, labelFont, valueFont, labelBrush, valueBrush);

        y += 2;
        g.DrawLine(dividerPen, x, y, x + innerWidth, y);
        y += 18;

        DrawStateBadge(g, x, y, _state, labelFont, valueFont, labelBrush);

        var versionSize = g.MeasureString(VersionText, versionFont);
        g.DrawString(VersionText, versionFont, versionBrush, x + innerWidth - versionSize.Width, y + 1);
    }

    private static string FormatVersion(Version? version) =>
        version is null ? "v2.1.0" : $"v{version.Major}.{version.Minor}.{version.Build}";

    private static (string Label, string Value) FormatPower(SystemStats stats)
    {
        if (stats.BatteryPercent is byte percent)
        {
            return ("Battery", stats.IsOnBattery ? $"{percent}%" : $"{percent}% \u26a1");
        }

        return ("Power", "Plugged in");
    }

    /// <summary>Draws a "Label  value%" line followed by a thin progress bar. Returns the next Y.</summary>
    private static int DrawBarRow(
        Graphics g, string label, double percent, int x, int y, int width,
        Font labelFont, Font valueFont, Brush labelBrush, Brush valueBrush, Color barColor)
    {
        string valueText = $"{percent:F0}%";
        var valueSize = g.MeasureString(valueText, valueFont);

        g.DrawString(label, labelFont, labelBrush, x, y);
        g.DrawString(valueText, valueFont, valueBrush, x + width - valueSize.Width, y - 1);

        int barY = y + 22;
        var track = new Rectangle(x, barY, width, 6);
        using var trackBrush = new SolidBrush(TrackColor);
        using var fillBrush = new SolidBrush(barColor);
        using var trackPath = RoundedRect(track, 3);
        g.FillPath(trackBrush, trackPath);

        int fillWidth = (int)(width * Math.Clamp(percent, 0, 100) / 100.0);
        if (fillWidth > 0)
        {
            using var fillPath = RoundedRect(new Rectangle(x, barY, fillWidth, 6), 3);
            g.FillPath(fillBrush, fillPath);
        }

        return y + 36;
    }

    /// <summary>Draws a label/value row without a progress bar. Returns the next Y.</summary>
    private static int DrawTextRow(
        Graphics g, string label, string value, int x, int y, int width,
        Font labelFont, Font valueFont, Brush labelBrush, Brush valueBrush)
    {
        var valueSize = g.MeasureString(value, valueFont);

        g.DrawString(label, labelFont, labelBrush, x, y);
        g.DrawString(value, valueFont, valueBrush, x + width - valueSize.Width, y - 1);

        return y + 24;
    }

    /// <summary>Draws "The cat is walking/running/sprinting" with the verb in color.</summary>
    private static void DrawStateBadge(
        Graphics g, int x, int y, CatState state,
        Font labelFont, Font valueFont, Brush labelBrush)
    {
        Color stateColor = state switch
        {
            CatState.Sprint => Color.FromArgb(255, 196, 88, 58),
            CatState.Run => Color.FromArgb(255, 214, 142, 52),
            _ => AccentTitle
        };

        string stateWord = state switch
        {
            CatState.Sprint => "sprinting",
            CatState.Run => "running",
            _ => "walking"
        };

        const string prefix = "The cat is ";
        float prefixWidth = g.MeasureString(prefix, labelFont).Width;

        using var stateBrush = new SolidBrush(stateColor);
        g.DrawString(prefix, labelFont, labelBrush, x, y);
        g.DrawString(stateWord, valueFont, stateBrush, x + prefixWidth, y - 1);
    }

    private static void DrawShadow(Graphics g, Rectangle card)
    {
        var shadow = new Rectangle(card.X + 1, card.Y + 3, card.Width, card.Height);
        using var path = RoundedRect(shadow, 16);
        using var brush = new SolidBrush(Color.FromArgb(72, 0, 0, 0));
        g.FillPath(brush, path);
    }

    private static void DrawCard(Graphics g, Rectangle card)
    {
        using var path = RoundedRect(card, 16);
        using var fill = new SolidBrush(CardFill);
        g.FillPath(fill, path);
    }

    private void DrawTail(Graphics g, Rectangle card)
    {
        int cx = Width / 2;
        int top = card.Bottom - 1;

        Point[] tail =
        [
            new(cx - 8, top),
            new(cx + 8, top),
            new(cx, top + TailHeight)
        ];

        using var fill = new SolidBrush(CardFill);
        g.FillPolygon(fill, tail);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return path;
        }

        int maxRadius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
        int d = Math.Max(1, maxRadius * 2);

        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// Installs a global low-level mouse hook so clicks on the desktop,
    /// taskbar, and other apps also dismiss the card. IMessageFilter only
    /// sees messages in our own process queue, which is not enough here.
    /// </summary>
    private sealed class ClickOutsideDismissFilter : IDisposable
    {
        private readonly StatsForm _form;
        private readonly System.Windows.Forms.Timer _armTimer;
        private readonly NativeMethods.LowLevelMouseProc _hookProc;
        private IntPtr _hookId = IntPtr.Zero;
        private bool _armed;

        public ClickOutsideDismissFilter(StatsForm form)
        {
            _form = form;
            _hookProc = OnMouseHook;
            _armTimer = new System.Windows.Forms.Timer();
            _armTimer.Tick += (_, _) =>
            {
                _armTimer.Stop();
                _armed = true;
            };
        }

        public void Enable(int afterDelayMs)
        {
            _armed = false;
            InstallHook();
            _armTimer.Interval = afterDelayMs;
            _armTimer.Start();
        }

        private void InstallHook()
        {
            if (_hookId != IntPtr.Zero)
            {
                return;
            }

            _hookId = NativeMethods.SetWindowsHookEx(
                NativeMethods.WhMouseLl,
                _hookProc,
                NativeMethods.GetModuleHandle(null),
                0);
        }

        private IntPtr OnMouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _armed && !_form.IsDisposed && _form.Visible)
            {
                int message = (int)wParam;
                if (message is NativeMethods.WmLButtonDown or NativeMethods.WmRButtonDown or NativeMethods.WmMButtonDown)
                {
                    var hookData = Marshal.PtrToStructure<NativeMethods.Msllhookstruct>(lParam);
                    if (!_form.IsClickOnVisibleContent(hookData.pt))
                    {
                        _form.BeginInvoke(DismissForm);
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private void DismissForm()
        {
            if (_form.IsDisposed || !_form.Visible)
            {
                return;
            }

            _form.DismissedByOutsideClick?.Invoke();
            _form.Close();
        }

        public void Dispose()
        {
            _armTimer.Stop();
            _armTimer.Dispose();

            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
    }
}
