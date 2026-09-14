using System.Drawing;
using System.Drawing.Imaging;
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

    private static bool _useInverted;

    // Black (original) and white (inverted) variants, each cached forever.
    private static readonly Icon[][] FrameSets = [LoadFrames(invert: false), LoadFrames(invert: true)];

    /// <summary>Whether the inverted (white) sprite set is currently active.</summary>
    public static bool IsInverted => _useInverted;

    /// <summary>Swaps between the default black cat and the inverted white cat.</summary>
    public static void ToggleColor() => _useInverted = !_useInverted;

    /// <summary>Gets the cached icon for a given frame (wraps around if out of range).</summary>
    public static Icon GetFrame(int frameIndex)
    {
        int index = ((frameIndex % FrameCount) + FrameCount) % FrameCount;
        return FrameSets[_useInverted ? 1 : 0][index];
    }

    private static Icon[] LoadFrames(bool invert)
    {
        Assembly assembly = typeof(CatIconFactory).Assembly;
        var frames = new Icon[FrameCount];

        for (int i = 0; i < FrameCount; i++)
        {
            string resourceName = $"CatTaskRunner.Assets.Cat.cat_{i}.png";
            using Stream stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing embedded cat sprite: {resourceName}");

            using var original = new Bitmap(stream);
            using Bitmap bitmap = invert ? InvertBitmap(original) : new Bitmap(original);
            frames[i] = IconFromBitmap(bitmap);
        }

        return frames;
    }

    /// <summary>Inverts RGB on every non-transparent pixel (black cat → white cat).</summary>
    private static Bitmap InvertBitmap(Bitmap original)
    {
        var inverted = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);

        for (int y = 0; y < original.Height; y++)
        {
            for (int x = 0; x < original.Width; x++)
            {
                Color pixel = original.GetPixel(x, y);
                if (pixel.A == 0)
                {
                    continue;
                }

                inverted.SetPixel(x, y, Color.FromArgb(pixel.A, 255 - pixel.R, 255 - pixel.G, 255 - pixel.B));
            }
        }

        return inverted;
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
