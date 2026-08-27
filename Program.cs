using System.Windows.Forms;

namespace CatTaskRunner;

internal static class Program
{
    /// <summary>
    /// Entry point. There is no main window - <see cref="TrayCatApplication"/>
    /// creates the tray icon, and Application.Run() keeps the process alive
    /// (pumping Windows messages for the tray icon) until the user picks
    /// "Exit" from its right-click menu.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var trayApp = new TrayCatApplication();
        Application.Run();
    }
}
