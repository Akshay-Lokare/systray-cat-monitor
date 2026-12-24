using System.Reflection;
using System.Windows.Forms;

namespace MeowMeter.Services;

/// <summary>MeowMeter brand icon (heart + cat) from embedded <c>Assets/icon.ico</c>.</summary>
public static class AppIcon
{
    private const string IconResourceSuffix = ".Assets.icon.ico";

    private static Icon? _cached;

    /// <summary>Shared icon instance; clone before assigning to a <see cref="Form"/> (forms dispose their icon).</summary>
    public static Icon Get()
    {
        if (_cached is not null)
        {
            return _cached;
        }

        Assembly assembly = typeof(AppIcon).Assembly;
        string? resourceName = Array.Find(
            assembly.GetManifestResourceNames(),
            name => name.EndsWith(IconResourceSuffix, StringComparison.OrdinalIgnoreCase));

        if (resourceName is not null)
        {
            using Stream stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing manifest resource {resourceName}.");
            _cached = new Icon(stream);
            return _cached;
        }

        Icon? extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _cached = extracted is not null
            ? (Icon)extracted.Clone()
            : (Icon)SystemIcons.Application.Clone();
        extracted?.Dispose();
        return _cached;
    }
}