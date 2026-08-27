using System.Runtime.InteropServices;

namespace CatTaskRunner.Services;

/// <summary>
/// Small Win32 interop helper.
/// </summary>
internal static class NativeMethods
{
    /// <summary>
    /// Bitmap.GetHicon() creates a native GDI icon handle that .NET does
    /// NOT clean up for you. Since we redraw the tray icon on every
    /// animation tick (several times a second, forever), forgetting to
    /// destroy the old handle would leak GDI objects until Windows
    /// eventually refuses to create new ones. Call this after cloning the
    /// icon into a managed System.Drawing.Icon.
    /// </summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr handle);
}
