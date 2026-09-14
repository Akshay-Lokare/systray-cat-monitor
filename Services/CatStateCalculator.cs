using CatTaskRunner.Models;

namespace CatTaskRunner.Services;

/// <summary>
/// Turns a raw <see cref="SystemStats"/> reading into one of the three cat
/// animation states. Thresholds are plain percentages - tweak them to taste.
/// </summary>
public static class CatStateCalculator
{
    /// <summary>Combined load at/above this makes the cat run instead of walk.</summary>
    public const double RunThreshold = 35;

    /// <summary>Combined load at/above this makes the cat sprint.</summary>
    public const double SprintThreshold = 70;

    public static CatState FromLoad(SystemStats stats) => FromCombined(stats.Combined);

    private static CatState FromCombined(double combined)
    {
        if (combined >= SprintThreshold)
        {
            return CatState.Sprint;
        }

        if (combined >= RunThreshold)
        {
            return CatState.Run;
        }

        return CatState.Walk;
    }
}
