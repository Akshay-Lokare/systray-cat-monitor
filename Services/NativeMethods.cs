using System.Drawing;
using System.Runtime.InteropServices;

namespace MeowMeter.Services;

/// <summary>
/// Small Win32 interop helpers.
/// </summary>
internal static class NativeMethods
{
    internal const int WhMouseLl = 14;
    internal const int WmLButtonDown = 0x0201;
    internal const int WmRButtonDown = 0x0204;
    internal const int WmMButtonDown = 0x0207;

    internal delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Msllhookstruct
    {
        public Point pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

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

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWindowsHookEx(IntPtr hHook);

    [DllImport("user32.dll")]
    internal static extern IntPtr CallNextHookEx(IntPtr hHook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr GetModuleHandle(string? lpModuleName);

    internal const int LvmSetExtendedListViewStyle = 0x1000 + 54;
    internal const int LwsExDoubleBuffer = 0x00010000;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
}
