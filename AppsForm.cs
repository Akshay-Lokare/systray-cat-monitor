using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MeowMeter.Models;
using MeowMeter.Services;

namespace MeowMeter;

/// <summary>
/// Resizable window listing top processes. Minimal layout; in Live mode
/// metrics ease toward fresh samples instead of jumping each tick.
/// </summary>
public sealed class AppsForm : Form
{
    private const int ColumnCpuWidth = 56;
    private const int ColumnMemoryWidth = 84;
    private const int ColumnPrivateWidth = 84;
    private const int InnerPadding = 18;
    private const int RefreshLiveMs = 1000;
    private const int RefreshSlowMs = 10_000;
    private const int AnimIntervalMs = 80;
    private const double AnimLerp = 0.35;
    private const double AnimStopEpsilon = 0.2;

    private const string UiFontFamily = "Segoe UI";

    private static readonly Color FormBack = Color.FromArgb(255, 22, 24, 28);
    private static readonly Color TextName = Color.FromArgb(255, 220, 223, 230);
    private static readonly Color TextValue = Color.FromArgb(255, 118, 124, 136);
    private static readonly Color WheelTrack = Color.FromArgb(255, 45, 49, 58);
    private static readonly Color WheelCpu = Color.FromArgb(255, 196, 154, 118);
    private static readonly Color WheelMemory = Color.FromArgb(255, 122, 158, 210);
    private static readonly Color WheelStorage = Color.FromArgb(255, 126, 172, 138);
    private static readonly Color DividerColor = Color.FromArgb(255, 40, 44, 52);
    private static readonly Color SelectFill = Color.FromArgb(255, 34, 40, 50);

    private readonly Font _summaryNameFont = new(UiFontFamily, 8.25f, FontStyle.Regular);
    private readonly Font _summaryValueFont = new(UiFontFamily, 8.25f, FontStyle.Regular);
    private readonly Font _summaryPercentFont = new(UiFontFamily, 9f, FontStyle.Regular);
    private readonly Font _summaryDetailFont = new(UiFontFamily, 7.25f, FontStyle.Regular);
    private readonly Font _headerFont = new(UiFontFamily, 7.75f, FontStyle.Regular);
    private readonly Brush _formBackBrush;
    private readonly Brush _textNameBrush;
    private readonly Brush _textValueBrush;
    private readonly Brush _selectBrush;
    private readonly Pen _dividerPen;

    private readonly SystemMonitor _systemMonitor;
    private readonly ProcessMonitor _processMonitor = new();
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly Panel _summaryPanel;
    private readonly Label _hintLabel;
    private readonly Panel _listFrame;
    private readonly ListView _processList;
    private readonly Panel _refreshModePanel;
    private readonly Button _liveRefreshButton;
    private readonly Button _slowRefreshButton;

    private SystemStats _targetStats;
    private double _displayCpu;
    private double _displayRam;
    private double _displayDisk;
    private double _displayRamUsed;
    private double _displayRamAvail;
    private double _displayRamTotal;
    private double _displayDiskUsed;
    private double _displayDiskFree;
    private int _summaryHeight = 178;
    private bool _liveRefresh = true;
    private int _refreshGeneration;
    private int _processSampleInFlight;

    public AppsForm(SystemMonitor systemMonitor)
    {
        _systemMonitor = systemMonitor;
        _formBackBrush = new SolidBrush(FormBack);
        _textNameBrush = new SolidBrush(TextName);
        _textValueBrush = new SolidBrush(TextValue);
        _selectBrush = new SolidBrush(SelectFill);
        _dividerPen = new Pen(DividerColor, 1f);

        Text = "MeowMeter — Apps";
        Size = new Size(460, 540);
        MinimumSize = new Size(380, 400);
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        BackColor = FormBack;
        ForeColor = TextName;
        Font = new Font(UiFontFamily, 9f, FontStyle.Regular);
        DoubleBuffered = true;

        _liveRefreshButton = CreateRefreshModeButton("Live");
        _liveRefreshButton.Click += (_, _) => SetLiveRefresh(true);
        _slowRefreshButton = CreateRefreshModeButton("Every 10s");
        _slowRefreshButton.Click += (_, _) => SetLiveRefresh(false);

        _refreshModePanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = FormBack,
            Padding = new Padding(InnerPadding, 2, InnerPadding, 4)
        };
        _refreshModePanel.Controls.Add(_slowRefreshButton);
        _refreshModePanel.Controls.Add(_liveRefreshButton);
        _refreshModePanel.Resize += (_, _) => LayoutRefreshModeButtons();

        _summaryPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = _summaryHeight,
            BackColor = FormBack,
            Padding = new Padding(InnerPadding, InnerPadding, InnerPadding, 0)
        };
        EnableDoubleBuffer(_summaryPanel);
        _summaryPanel.Paint += SummaryPanel_Paint;

        _hintLabel = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ForeColor = TextValue,
            Font = new Font(UiFontFamily, 7.5f, FontStyle.Regular),
            Padding = new Padding(InnerPadding + 4, 0, InnerPadding, 8),
            Text = "Top apps by CPU · working set · private RAM"
        };

        _processList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            BorderStyle = BorderStyle.None,
            BackColor = FormBack,
            ForeColor = TextName,
            Font = new Font(UiFontFamily, 9f, FontStyle.Regular),
            OwnerDraw = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _processList.Columns.Add("Application", 180);
        _processList.Columns.Add("CPU", ColumnCpuWidth, HorizontalAlignment.Right);
        _processList.Columns.Add("Memory", ColumnMemoryWidth, HorizontalAlignment.Right);
        _processList.Columns.Add("Private", ColumnPrivateWidth, HorizontalAlignment.Right);
        _processList.DrawColumnHeader += ProcessList_DrawColumnHeader;
        _processList.DrawItem += ProcessList_DrawItem;
        _processList.DrawSubItem += ProcessList_DrawSubItem;
        _processList.HandleCreated += (_, _) => EnableListViewDoubleBuffer();

        _listFrame = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(InnerPadding, 0, InnerPadding, InnerPadding),
            BackColor = FormBack
        };
        EnableDoubleBuffer(_listFrame);

        _listFrame.Controls.Add(_processList);

        Controls.Add(_listFrame);
        Controls.Add(_hintLabel);
        Controls.Add(_summaryPanel);
        Controls.Add(_refreshModePanel);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = RefreshLiveMs };
        _refreshTimer.Tick += (_, _) => RefreshData();
        _animTimer = new System.Windows.Forms.Timer { Interval = AnimIntervalMs };
        _animTimer.Tick += (_, _) => AnimateTowardTargets();

        SetLiveRefresh(true);

        VisibleChanged += (_, _) => UpdateAnimTimer();
        Resize += (_, _) => ApplyLayout();
        Shown += (_, _) =>
        {
            PositionAtTopOfScreen();
            LayoutRefreshModeButtons();
            RefreshData();
            ApplyLayout();
            _refreshTimer.Start();
            UpdateAnimTimer();
        };

        FormClosed += (_, _) =>
        {
            _refreshTimer.Stop();
            _animTimer.Stop();
            _summaryNameFont.Dispose();
            _summaryValueFont.Dispose();
            _summaryPercentFont.Dispose();
            _summaryDetailFont.Dispose();
            _headerFont.Dispose();
            _formBackBrush.Dispose();
            _textNameBrush.Dispose();
            _textValueBrush.Dispose();
            _selectBrush.Dispose();
            _dividerPen.Dispose();
        };
    }

    private void EnableListViewDoubleBuffer()
    {
        if (!_processList.IsHandleCreated)
        {
            return;
        }

        NativeMethods.SendMessage(
            _processList.Handle,
            NativeMethods.LvmSetExtendedListViewStyle,
            NativeMethods.LwsExDoubleBuffer,
            NativeMethods.LwsExDoubleBuffer);
    }

    private sealed class ProcessRowState
    {
        public int Pid { get; init; }
        public double DisplayCpu { get; set; }
        public double TargetCpu { get; set; }
        public double DisplayWorking { get; set; }
        public double TargetWorking { get; set; }
        public double DisplayPrivate { get; set; }
        public double TargetPrivate { get; set; }

        public void SnapToTargets()
        {
            DisplayCpu = TargetCpu;
            DisplayWorking = TargetWorking;
            DisplayPrivate = TargetPrivate;
        }
    }

    private Button CreateRefreshModeButton(string text)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Font = new Font(UiFontFamily, 8.25f, FontStyle.Regular),
            Height = 24,
            Cursor = Cursors.Hand,
            TabStop = false,
            BackColor = FormBack,
            ForeColor = TextValue
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = FormBack;
        button.FlatAppearance.MouseDownBackColor = FormBack;
        return button;
    }

    private void LayoutRefreshModeButtons()
    {
        int gap = 8;
        int half = (_refreshModePanel.ClientSize.Width - gap) / 2;
        int y = 2;
        _liveRefreshButton.SetBounds(0, y, half, 24);
        _slowRefreshButton.SetBounds(half + gap, y, half, 24);
        StyleRefreshModeButton(_liveRefreshButton, _liveRefresh);
        StyleRefreshModeButton(_slowRefreshButton, !_liveRefresh);
    }

    private void StyleRefreshModeButton(Button button, bool selected)
    {
        button.ForeColor = selected ? TextName : TextValue;
        button.Font = new Font(UiFontFamily, 8f, FontStyle.Regular);
    }

    private void SetLiveRefresh(bool live)
    {
        _liveRefresh = live;
        _refreshTimer.Interval = live ? RefreshLiveMs : RefreshSlowMs;
        _hintLabel.Text = live
            ? "Top apps by CPU · working set · private RAM · live"
            : "Top apps by CPU · working set · private RAM · every 10s";
        LayoutRefreshModeButtons();
        ApplyLayout();
        UpdateAnimTimer();
        RefreshData();

        if (Visible)
        {
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }
    }

    private void UpdateAnimTimer()
    {
        if (Visible && _liveRefresh)
        {
            _animTimer.Start();
        }
        else
        {
            _animTimer.Stop();
        }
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

    private void SummaryPanel_Paint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        int innerWidth = _summaryPanel.Width - InnerPadding * 2;
        int wheelDiameter = Math.Clamp(Math.Min(88, (innerWidth - 24) / 3), 64, 88);
        int wheelBlockHeight = wheelDiameter + 28;
        int spacing = Math.Max(8, (innerWidth - wheelDiameter * 3) / 4);
        int top = 6;

        DrawUsageWheel(g, spacing + wheelDiameter / 2, top + wheelDiameter / 2, wheelDiameter, _displayCpu, "CPU", WheelCpu);
        int x2 = spacing * 2 + wheelDiameter + wheelDiameter / 2;
        DrawUsageWheel(g, x2, top + wheelDiameter / 2, wheelDiameter, _displayRam, "Memory", WheelMemory);
        int x3 = spacing * 3 + wheelDiameter * 2 + wheelDiameter / 2;
        DrawUsageWheel(g, x3, top + wheelDiameter / 2, wheelDiameter, _displayDisk, "Storage", WheelStorage);

        int detailY = top + wheelBlockHeight;
        var ramUsed = (ulong)Math.Max(0, _displayRamUsed);
        var ramTotal = (ulong)Math.Max(0, _displayRamTotal);
        var diskUsed = (ulong)Math.Max(0, _displayDiskUsed);
        var diskFree = (ulong)Math.Max(0, _displayDiskFree);
        string detail =
            $"RAM {ByteFormatter.Format(ramUsed)} / {ByteFormatter.Format(ramTotal)} · disk {ByteFormatter.Format(diskUsed)} ({ByteFormatter.Format(diskFree)} free)";
        g.DrawString(detail, _summaryDetailFont, _textValueBrush, new RectangleF(InnerPadding, detailY, innerWidth, 28));
    }

    private void DrawUsageWheel(Graphics g, int centerX, int centerY, int diameter, double percent, string name, Color arcColor)
    {
        float stroke = Math.Max(4f, diameter * 0.065f);
        float radius = diameter / 2f - stroke;
        var rect = new RectangleF(centerX - radius, centerY - radius, radius * 2, radius * 2);

        using var trackPen = new Pen(WheelTrack, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        using var arcPen = new Pen(arcColor, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        g.DrawArc(trackPen, rect, 0, 360);

        float sweep = (float)(Math.Clamp(percent, 0, 100) / 100.0 * 360.0);
        if (sweep >= 0.5f)
        {
            g.DrawArc(arcPen, rect, -90, sweep);
        }

        string valueText = $"{percent:F0}%";
        var valueSize = g.MeasureString(valueText, _summaryPercentFont);
        g.DrawString(
            valueText,
            _summaryPercentFont,
            _textValueBrush,
            centerX - valueSize.Width / 2f,
            centerY - valueSize.Height / 2f - 1);

        var nameSize = g.MeasureString(name, _summaryNameFont);
        g.DrawString(
            name,
            _summaryNameFont,
            _textNameBrush,
            centerX - nameSize.Width / 2f,
            centerY + radius + 6);
    }

    private void ProcessList_DrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        e.Graphics.FillRectangle(_formBackBrush, e.Bounds);
        e.Graphics.DrawLine(_dividerPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        var format = new StringFormat { LineAlignment = StringAlignment.Center };
        if (e.Header?.TextAlign == HorizontalAlignment.Right)
        {
            format.Alignment = StringAlignment.Far;
        }

        var textBounds = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
        e.Graphics.DrawString(e.Header?.Text ?? string.Empty, _headerFont, _textNameBrush, textBounds, format);
    }

    private void ProcessList_DrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        e.DrawDefault = false;
    }

    private void ProcessList_DrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null)
        {
            return;
        }

        e.Graphics.FillRectangle(e.Item.Selected ? _selectBrush : _formBackBrush, e.Bounds);

        Brush textBrush = e.ColumnIndex == 0 ? _textNameBrush : _textValueBrush;
        var format = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        if (e.Header?.TextAlign == HorizontalAlignment.Right)
        {
            format.Alignment = StringAlignment.Far;
        }

        var textBounds = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
        e.Graphics.DrawString(e.SubItem?.Text ?? string.Empty, _processList.Font, textBrush, textBounds, format);
    }

    private void ApplyLayout()
    {
        int textWidth = Math.Max(200, ClientSize.Width - InnerPadding * 2 - 8);
        _hintLabel.MaximumSize = new Size(textWidth, 0);

        _summaryHeight = Math.Max(178, 150 + (_hintLabel.PreferredHeight > 20 ? 12 : 0));
        _summaryPanel.Height = _summaryHeight;

        LayoutListColumns();
        _summaryPanel.Invalidate();
    }

    private void LayoutListColumns()
    {
        if (_processList.Columns.Count < 4)
        {
            return;
        }

        int fixedWidth = ColumnCpuWidth + ColumnMemoryWidth + ColumnPrivateWidth + 12;
        int appWidth = Math.Max(100, _processList.ClientSize.Width - fixedWidth);

        _processList.Columns[0].Width = appWidth;
        _processList.Columns[1].Width = ColumnCpuWidth;
        _processList.Columns[2].Width = ColumnMemoryWidth;
        _processList.Columns[3].Width = ColumnPrivateWidth;
    }

    private void PositionAtTopOfScreen()
    {
        Screen screen = Screen.FromPoint(Cursor.Position);
        Rectangle area = screen.WorkingArea;
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + 12);
    }

    private void RefreshData()
    {
        if (IsDisposed)
        {
            return;
        }

        _targetStats = _systemMonitor.GetCurrentStats();

        if (!_liveRefresh)
        {
            SnapSummaryToTarget();
            _summaryPanel.Invalidate();
        }
        else
        {
            _animTimer.Start();
        }

        if (Interlocked.CompareExchange(ref _processSampleInFlight, 1, 0) != 0)
        {
            return;
        }

        int generation = Interlocked.Increment(ref _refreshGeneration);
        Task.Run(() =>
        {
            try
            {
                IReadOnlyList<ProcessUsage> processes = _processMonitor.SampleTopProcesses(20);
                if (generation != Volatile.Read(ref _refreshGeneration))
                {
                    return;
                }

                BeginInvoke(() =>
                {
                    Interlocked.Exchange(ref _processSampleInFlight, 0);
                    if (IsDisposed)
                    {
                        return;
                    }

                    ApplyProcessSample(processes);
                });
            }
            catch
            {
                BeginInvoke(() => Interlocked.Exchange(ref _processSampleInFlight, 0));
            }
        });
    }

    private void ApplyProcessSample(IReadOnlyList<ProcessUsage> processes)
    {
        if (!_liveRefresh)
        {
            SnapSummaryToTarget();
        }

        SyncProcessList(processes, snap: !_liveRefresh);

        if (_liveRefresh)
        {
            _animTimer.Start();
        }
        else
        {
            _summaryPanel.Invalidate();
            _processList.Invalidate();
        }
    }

    private void SnapSummaryToTarget()
    {
        _displayCpu = _targetStats.CpuPercent;
        _displayRam = _targetStats.RamPercent;
        _displayDisk = _targetStats.DiskPercent;
        _displayRamUsed = _targetStats.UsedPhysicalBytes;
        _displayRamAvail = _targetStats.AvailablePhysicalBytes;
        _displayRamTotal = _targetStats.TotalPhysicalBytes;
        _displayDiskUsed = _targetStats.UsedDiskBytes;
        _displayDiskFree = _targetStats.DiskFreeBytes;
    }

    private void SyncProcessList(IReadOnlyList<ProcessUsage> processes, bool snap)
    {
        if (TryUpdateProcessListInPlace(processes, snap))
        {
            return;
        }

        var byPid = new Dictionary<int, ProcessRowState>();
        foreach (ListViewItem item in _processList.Items)
        {
            if (item.Tag is ProcessRowState state)
            {
                byPid[state.Pid] = state;
            }
        }

        _processList.BeginUpdate();
        try
        {
            _processList.Items.Clear();

            foreach (ProcessUsage process in processes)
            {
                if (!byPid.TryGetValue(process.Pid, out ProcessRowState? state))
                {
                    state = new ProcessRowState
                    {
                        Pid = process.Pid,
                        DisplayCpu = process.CpuPercent,
                        DisplayWorking = process.WorkingSetBytes,
                        DisplayPrivate = process.PrivateBytes
                    };
                }

                UpdateRowTargets(state, process, snap);
                var item = new ListViewItem(process.Name) { Tag = state };
                ApplyRowStateToItem(item, state);
                _processList.Items.Add(item);
            }
        }
        finally
        {
            _processList.EndUpdate();
        }
    }

    private bool TryUpdateProcessListInPlace(IReadOnlyList<ProcessUsage> processes, bool snap)
    {
        if (_processList.Items.Count != processes.Count)
        {
            return false;
        }

        for (int i = 0; i < processes.Count; i++)
        {
            if (_processList.Items[i].Tag is not ProcessRowState state || state.Pid != processes[i].Pid)
            {
                return false;
            }
        }

        _processList.BeginUpdate();
        try
        {
            for (int i = 0; i < processes.Count; i++)
            {
                ListViewItem item = _processList.Items[i];
                ProcessUsage process = processes[i];
                var state = (ProcessRowState)item.Tag!;

                if (!string.Equals(item.Text, process.Name, StringComparison.Ordinal))
                {
                    item.Text = process.Name;
                }

                UpdateRowTargets(state, process, snap);
                ApplyRowStateToItem(item, state);
            }
        }
        finally
        {
            _processList.EndUpdate();
        }

        if (snap)
        {
            for (int i = 0; i < _processList.Items.Count; i++)
            {
                _processList.RedrawItems(i, i, false);
            }
        }

        return true;
    }

    private static void UpdateRowTargets(ProcessRowState state, ProcessUsage process, bool snap)
    {
        state.TargetCpu = process.CpuPercent;
        state.TargetWorking = process.WorkingSetBytes;
        state.TargetPrivate = process.PrivateBytes;
        if (snap)
        {
            state.SnapToTargets();
        }
    }

    private static void ApplyRowStateToItem(ListViewItem item, ProcessRowState state)
    {
        if (item.SubItems.Count < 4)
        {
            item.SubItems.Add($"{state.DisplayCpu:F0}%");
            item.SubItems.Add(ByteFormatter.Format((ulong)Math.Max(0, state.DisplayWorking)));
            item.SubItems.Add(ByteFormatter.Format((ulong)Math.Max(0, state.DisplayPrivate)));
        }
        else
        {
            item.SubItems[1].Text = $"{state.DisplayCpu:F0}%";
            item.SubItems[2].Text = ByteFormatter.Format((ulong)Math.Max(0, state.DisplayWorking));
            item.SubItems[3].Text = ByteFormatter.Format((ulong)Math.Max(0, state.DisplayPrivate));
        }
    }

    private void AnimateTowardTargets()
    {
        if (!_liveRefresh || !Visible)
        {
            return;
        }

        bool summaryAnimating = Advance(
            ref _displayCpu, _targetStats.CpuPercent)
            | Advance(ref _displayRam, _targetStats.RamPercent)
            | Advance(ref _displayDisk, _targetStats.DiskPercent)
            | Advance(ref _displayRamUsed, _targetStats.UsedPhysicalBytes)
            | Advance(ref _displayRamAvail, _targetStats.AvailablePhysicalBytes)
            | Advance(ref _displayRamTotal, _targetStats.TotalPhysicalBytes)
            | Advance(ref _displayDiskUsed, _targetStats.UsedDiskBytes)
            | Advance(ref _displayDiskFree, _targetStats.DiskFreeBytes);

        if (summaryAnimating)
        {
            _summaryPanel.Invalidate();
        }

        bool listAnimating = false;
        for (int i = 0; i < _processList.Items.Count; i++)
        {
            ListViewItem item = _processList.Items[i];
            if (item.Tag is not ProcessRowState state)
            {
                continue;
            }

            double cpu = state.DisplayCpu;
            double working = state.DisplayWorking;
            double priv = state.DisplayPrivate;
            bool rowAnimating = Advance(ref cpu, state.TargetCpu)
                | Advance(ref working, state.TargetWorking)
                | Advance(ref priv, state.TargetPrivate);
            state.DisplayCpu = cpu;
            state.DisplayWorking = working;
            state.DisplayPrivate = priv;

            if (!rowAnimating)
            {
                continue;
            }

            listAnimating = true;
            if (ApplyRowStateToItemIfChanged(item, state))
            {
                _processList.RedrawItems(i, i, false);
            }
        }

        if (!summaryAnimating && !listAnimating)
        {
            _animTimer.Stop();
        }
    }

    private static bool Advance(ref double value, double target)
    {
        if (Math.Abs(value - target) <= AnimStopEpsilon)
        {
            if (value != target)
            {
                value = target;
                return true;
            }

            return false;
        }

        value = Lerp(value, target);
        return true;
    }

    private static double Lerp(double from, double to) => from + (to - from) * AnimLerp;

    private static bool ApplyRowStateToItemIfChanged(ListViewItem item, ProcessRowState state)
    {
        string cpu = $"{state.DisplayCpu:F0}%";
        string mem = ByteFormatter.Format((ulong)Math.Max(0, state.DisplayWorking));
        string priv = ByteFormatter.Format((ulong)Math.Max(0, state.DisplayPrivate));

        if (item.SubItems.Count < 4)
        {
            ApplyRowStateToItem(item, state);
            return true;
        }

        bool changed = false;
        if (item.SubItems[1].Text != cpu)
        {
            item.SubItems[1].Text = cpu;
            changed = true;
        }

        if (item.SubItems[2].Text != mem)
        {
            item.SubItems[2].Text = mem;
            changed = true;
        }

        if (item.SubItems[3].Text != priv)
        {
            item.SubItems[3].Text = priv;
            changed = true;
        }

        return changed;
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

    private static void EnableDoubleBuffer(Control control)
    {
        typeof(Control).InvokeMember(
            "DoubleBuffered",
            System.Reflection.BindingFlags.SetProperty |
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic,
            null,
            control,
            [true]);
    }
}
