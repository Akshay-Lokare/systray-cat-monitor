using System.Windows.Forms;

namespace CatTaskRunner;

internal static class Program
{
    /// <summary>
    /// Entry point. There is no main window - <see cref="TrayCatApplication"/>
    /// creates the tray icon. <see cref="TrayApplicationContext"/> keeps the
    /// message loop alive until the user picks Exit.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var trayApp = new TrayCatApplication();
        Application.Run(new TrayApplicationContext(trayApp));
    }
}

/// <summary>
/// Tray-only apps have no main form, so we use ApplicationContext and call
/// ExitThread() on shutdown instead of Application.Exit(), which often fails
/// to stop the process when only a NotifyIcon is present.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly TrayCatApplication _trayApp;

    public TrayApplicationContext(TrayCatApplication trayApp)
    {
        _trayApp = trayApp;
        MainForm = new HiddenTrayHostForm();
        _trayApp.ShutdownRequested += (_, _) => ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _trayApp.Dispose();
        }

        base.Dispose(disposing);
    }
}
