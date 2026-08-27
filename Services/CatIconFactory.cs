using System.Drawing;
using System.Reflection;

namespace CatTaskRunner.Services;

/// <summary>
/// Loads the real RunCat 365 running-cat sprite frames (embedded as
/// resources, see Assets/Cat/*.png and NOTICE.md) and turns each one into a
/// Windows <see cref="Icon"/> that a <see cref="System.Windows.Forms.NotifyIcon"/>
/// can show in the notification area next to Wi-Fi/volume/battery.
///
/// The 5 frames together form one full running stride and never change.
/// The app cycles through them on a repeating loop forever; what changes
/// between Walk / Run / Sprint is only how *fast* that loop plays.
/// </summary>
public static class CatIconFactory
{
    public const int FrameCount = 5;

    // The frames are static art, so we decode + convert each one to an
    // Icon exactly once and hand out the same cached instances forever,
    // instead of re-creating a native icon handle on every animation tick.
    private static readonly Icon[] Frames = LoadFrames();

    /// <summary>Gets the cached icon for a given frame (wraps around if out of range).</summary>
    public static Icon GetFrame(int frameIndex)
    {
        int index = ((frameIndex % FrameCount) + FrameCount) % FrameCount;
        return Frames[index];
    }

    private static Icon[] LoadFrames()
    {
        Assembly assembly = typeof(CatIconFactory).Assembly;
        var frames = new Icon[FrameCount];

        for (int i = 0; i < FrameCount; i++)
        {
            string resourceName = $"CatTaskRunner.Assets.Cat.cat_{i}.png";
            using Stream stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing embedded cat sprite: {resourceName}");

            using var bitmap = new Bitmap(stream);
            frames[i] = IconFromBitmap(bitmap);
        }

        return frames;
    }

    private static Icon IconFromBitmap(Bitmap bitmap)
    {
        // Bitmap.GetHicon() hands back a *native* GDI handle that .NET
        // won't free on its own. We wrap it long enough to clone its pixel
        // data into a fully managed Icon, then immediately destroy the
        // native handle so nothing leaks.
        nint hIcon = bitmap.GetHicon();
        try
        {
            using var handleIcon = Icon.FromHandle(hIcon);
            return (Icon)handleIcon.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }
}
