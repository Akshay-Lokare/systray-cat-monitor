namespace CatTaskRunner.Models;

/// <summary>
/// The three animation states the cat can be in. Each one maps to a
/// different pose in <see cref="CatTaskRunner.Controls.CatSprite"/> and a
/// different movement speed in the main window.
/// </summary>
public enum CatState
{
    Walk,
    Run,
    Sprint
}
