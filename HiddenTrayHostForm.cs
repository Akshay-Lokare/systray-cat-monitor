namespace CatTaskRunner;

/// <summary>
/// Invisible form that owns the application message loop without appearing
/// in the taskbar. Without this, the first shown form (StatsForm) becomes
/// the main window and gets a taskbar button.
/// </summary>
internal sealed class HiddenTrayHostForm : Form
{
    public HiddenTrayHostForm()
    {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        Size = new Size(1, 1);
        Opacity = 0;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-32000, -32000);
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

    protected override void SetVisibleCore(bool value)
    {
        if (!IsHandleCreated && !value)
        {
            return;
        }

        base.SetVisibleCore(false);
    }
}
